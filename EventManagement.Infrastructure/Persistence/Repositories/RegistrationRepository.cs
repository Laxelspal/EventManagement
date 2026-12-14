using System.Linq.Dynamic.Core;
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

    public Task<Registration?> GetDetailsByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => QueryWithDetails().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<PagedResultDto<Registration>> SearchAsync(
        RegistrationQueryParameters query,
        RegistrationScope scope,
        CancellationToken cancellationToken = default)
    {
        var search = query.GetNormalizedSearch();
        var eventFilter = scope.EventId ?? query.EventId;

        var registrations = QueryWithDetails()
            .WhereIf(scope.UserId.HasValue, r => r.UserId == scope.UserId!.Value)
            .WhereIf(eventFilter.HasValue, r => r.EventId == eventFilter!.Value)
            .WhereIf(query.Status.HasValue, r => r.Status == query.Status!.Value)
            .WhereIf(query.FromDateUtc.HasValue, r => r.RegisteredAtUtc >= query.FromDateUtc!.Value)
            .WhereIf(query.ToDateUtc.HasValue, r => r.RegisteredAtUtc <= query.ToDateUtc!.Value)
            .WhereIf(
                search is not null,
                r => r.TicketCode.Contains(search!) ||
                     r.Event.Title.Contains(search!) ||
                     r.User.FullName.Contains(search!) ||
                     r.User.Email.Contains(search!))
            .OrderBy(string.IsNullOrWhiteSpace(query.SortBy) ? "RegisteredAtUtc desc" : query.SortBy);

        return registrations.ToPagedResultAsync(query, cancellationToken);
    }

    private IQueryable<Registration> QueryWithDetails()
        => DbSet.AsNoTracking()
            .Include(r => r.Event)
            .Include(r => r.User);
}
