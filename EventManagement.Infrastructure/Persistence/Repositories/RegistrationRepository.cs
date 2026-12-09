using System.Linq.Expressions;
using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Registrations;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class RegistrationRepository : EfRepository<Registration>, IRegistrationRepository
{
    private static readonly Expression<Func<Registration, RegistrationDto>> ToDto = r => new RegistrationDto
    {
        Id = r.Id,
        EventId = r.EventId,
        EventTitle = r.Event.Title,
        EventSlug = r.Event.Slug,
        EventStartAtUtc = r.Event.StartAtUtc,
        EventEndAtUtc = r.Event.EndAtUtc,
        VenueName = r.Event.VenueName,
        City = r.Event.City,
        IsOnline = r.Event.IsOnline,
        EventStatus = r.Event.Status,
        Currency = r.Event.Currency,
        UserId = r.UserId,
        AttendeeFullName = r.User.FullName,
        AttendeeEmail = r.User.Email,
        TicketCode = r.TicketCode,
        UnitPrice = r.UnitPrice,
        Status = r.Status,
        RegisteredAtUtc = r.RegisteredAtUtc,
        CancelledAtUtc = r.CancelledAtUtc,
        CancellationReason = r.CancellationReason
    };

    private static readonly IReadOnlyDictionary<string, Func<IQueryable<Registration>, bool, IOrderedQueryable<Registration>>> SortMap =
        new Dictionary<string, Func<IQueryable<Registration>, bool, IOrderedQueryable<Registration>>>(StringComparer.OrdinalIgnoreCase)
        {
            ["status"] = (q, desc) => desc
                ? q.OrderByDescending(r => r.Status).ThenByDescending(r => r.RegisteredAtUtc)
                : q.OrderBy(r => r.Status).ThenBy(r => r.RegisteredAtUtc),
            ["eventstartat"] = (q, desc) => desc
                ? q.OrderByDescending(r => r.Event.StartAtUtc)
                : q.OrderBy(r => r.Event.StartAtUtc),
            ["attendeename"] = (q, desc) => desc
                ? q.OrderByDescending(r => r.User.FullName)
                : q.OrderBy(r => r.User.FullName)
        };

    private static readonly Func<IQueryable<Registration>, bool, IOrderedQueryable<Registration>> DefaultSort =
        (q, desc) => desc
            ? q.OrderByDescending(r => r.RegisteredAtUtc)
            : q.OrderBy(r => r.RegisteredAtUtc);

    public RegistrationRepository(AppDbContext dbContext) : base(dbContext)
    {
    }

    public Task AcquireEventLockAsync(Guid eventId, CancellationToken cancellationToken = default)
        => DbContext.Database.IsSqlServer()
            ? DbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM [Events] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {eventId} AND [IsDeleted] = 0",
                cancellationToken)
            : Task.CompletedTask;

    public Task AcquireRegistrationLockAsync(Guid registrationId, CancellationToken cancellationToken = default)
        => DbContext.Database.IsSqlServer()
            ? DbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM [Registrations] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {registrationId} AND [IsDeleted] = 0",
                cancellationToken)
            : Task.CompletedTask;

    public Task<Registration?> GetByIdWithEventAsync(Guid id, CancellationToken cancellationToken = default)
        => DbSet
            .Include(r => r.Event)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<Registration?> GetByTicketCodeWithEventAsync(string ticketCode, CancellationToken cancellationToken = default)
        => DbSet
            .Include(r => r.Event)
            .FirstOrDefaultAsync(r => r.TicketCode == ticketCode, cancellationToken);

    public Task<bool> HasActiveRegistrationAsync(
        Guid eventId,
        Guid userId,
        CancellationToken cancellationToken = default)
        => DbSet.AsNoTracking().AnyAsync(
            r => r.EventId == eventId && r.UserId == userId && r.Status != RegistrationStatus.Cancelled,
            cancellationToken);

    public Task<bool> ExistsByTicketCodeAsync(string ticketCode, CancellationToken cancellationToken = default)
        => DbSet.AsNoTracking().AnyAsync(r => r.TicketCode == ticketCode, cancellationToken);

    public Task<RegistrationDto?> GetDetailsByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => DbSet.AsNoTracking().Where(r => r.Id == id).Select(ToDto).FirstOrDefaultAsync(cancellationToken);

    public Task<PagedResultDto<RegistrationDto>> SearchAsync(
        RegistrationQueryParameters query,
        RegistrationScope scope,
        CancellationToken cancellationToken = default)
    {
        var registrations = DbSet.AsNoTracking();

        if (scope.UserId.HasValue)
        {
            registrations = registrations.Where(r => r.UserId == scope.UserId.Value);
        }

        var eventFilter = scope.EventId ?? query.EventId;
        if (eventFilter.HasValue)
        {
            registrations = registrations.Where(r => r.EventId == eventFilter.Value);
        }

        if (query.Status.HasValue)
        {
            registrations = registrations.Where(r => r.Status == query.Status.Value);
        }

        if (query.FromDateUtc.HasValue)
        {
            registrations = registrations.Where(r => r.RegisteredAtUtc >= query.FromDateUtc.Value);
        }

        if (query.ToDateUtc.HasValue)
        {
            registrations = registrations.Where(r => r.RegisteredAtUtc <= query.ToDateUtc.Value);
        }

        registrations = registrations.ApplySearch(
            query.Search,
            pattern => r =>
                EF.Functions.Like(r.TicketCode, pattern, QueryableExtensions.LikeEscapeChar) ||
                EF.Functions.Like(r.Event.Title, pattern, QueryableExtensions.LikeEscapeChar) ||
                EF.Functions.Like(r.User.FullName, pattern, QueryableExtensions.LikeEscapeChar) ||
                EF.Functions.Like(r.User.Email, pattern, QueryableExtensions.LikeEscapeChar));

        return registrations
            .ApplySorting(query.SortBy, query.IsDescending, SortMap, DefaultSort)
            .ToPagedResultAsync(query, ToDto, cancellationToken);
    }
}
