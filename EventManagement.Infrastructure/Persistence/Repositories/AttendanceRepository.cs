using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Attendance;
using EventManagement.Application.DTOs.Common;
using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class AttendanceRepository : EfRepository<Attendance>, IAttendanceRepository
{
    private static readonly IReadOnlyDictionary<string, Func<IQueryable<Attendance>, bool, IOrderedQueryable<Attendance>>> SortMap =
        new Dictionary<string, Func<IQueryable<Attendance>, bool, IOrderedQueryable<Attendance>>>(StringComparer.OrdinalIgnoreCase)
        {
            ["checkedinat"] = (q, desc) => desc
                ? q.OrderByDescending(a => a.CheckedInAtUtc)
                : q.OrderBy(a => a.CheckedInAtUtc),
            ["checkedoutat"] = (q, desc) => desc
                ? q.OrderByDescending(a => a.CheckedOutAtUtc)
                : q.OrderBy(a => a.CheckedOutAtUtc),
            ["attendeename"] = (q, desc) => desc
                ? q.OrderByDescending(a => a.Registration.User.FullName)
                : q.OrderBy(a => a.Registration.User.FullName),
            ["status"] = (q, desc) => desc
                ? q.OrderByDescending(a => a.Status).ThenByDescending(a => a.CheckedInAtUtc)
                : q.OrderBy(a => a.Status).ThenBy(a => a.CheckedInAtUtc)
        };

    private static readonly Func<IQueryable<Attendance>, bool, IOrderedQueryable<Attendance>> DefaultSort =
        (q, desc) => desc
            ? q.OrderByDescending(a => a.CheckedInAtUtc)
            : q.OrderBy(a => a.CheckedInAtUtc);

    public AttendanceRepository(AppDbContext dbContext) : base(dbContext)
    {
    }

    public Task<bool> ExistsByRegistrationIdAsync(Guid registrationId, CancellationToken cancellationToken = default)
        => DbSet.AsNoTracking().AnyAsync(a => a.RegistrationId == registrationId, cancellationToken);

    public Task<Attendance?> GetByRegistrationIdAsync(Guid registrationId, CancellationToken cancellationToken = default)
        => DbSet.FirstOrDefaultAsync(a => a.RegistrationId == registrationId, cancellationToken);

    public Task<Attendance?> GetDetailsByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => QueryWithDetails().FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<PagedResultDto<Attendance>> GetByEventAsync(
        Guid eventId,
        AttendanceQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var attendances = QueryWithDetails()
            .Where(a => a.Registration.EventId == eventId);

        if (query.Status.HasValue)
        {
            attendances = attendances.Where(a => a.Status == query.Status.Value);
        }

        attendances = attendances.ApplySearch(
            query.Search,
            pattern => a =>
                EF.Functions.Like(a.Registration.TicketCode, pattern, QueryableExtensions.LikeEscapeChar) ||
                EF.Functions.Like(a.Registration.User.FullName, pattern, QueryableExtensions.LikeEscapeChar) ||
                EF.Functions.Like(a.Registration.User.Email, pattern, QueryableExtensions.LikeEscapeChar));

        return attendances
            .ApplySorting(query.SortBy, query.IsDescending, SortMap, DefaultSort)
            .ToPagedResultAsync(query, cancellationToken);
    }

    private IQueryable<Attendance> QueryWithDetails()
        => DbSet.AsNoTracking()
            .Include(a => a.Registration)
                .ThenInclude(r => r.Event)
            .Include(a => a.Registration)
                .ThenInclude(r => r.User)
            .Include(a => a.CheckedInByUser);
}
