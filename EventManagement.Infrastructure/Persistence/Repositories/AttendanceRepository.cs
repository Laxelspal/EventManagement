using System.Linq.Dynamic.Core;
using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Attendance;
using EventManagement.Application.DTOs.Common;
using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class AttendanceRepository : EfRepository<Attendance>, IAttendanceRepository
{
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
        var search = query.GetNormalizedSearch();

        var attendances = QueryWithDetails()
            .Where(a => a.Registration.EventId == eventId)
            .WhereIf(query.Status.HasValue, a => a.Status == query.Status!.Value)
            .WhereIf(
                search is not null,
                a => a.Registration.TicketCode.Contains(search!) ||
                     a.Registration.User.FullName.Contains(search!) ||
                     a.Registration.User.Email.Contains(search!))
            .OrderBy(string.IsNullOrWhiteSpace(query.SortBy) ? "CheckedInAtUtc asc" : query.SortBy);

        return attendances.ToPagedResultAsync(query, cancellationToken);
    }

    private IQueryable<Attendance> QueryWithDetails()
        => DbSet.AsNoTracking()
            .Include(a => a.Registration)
                .ThenInclude(r => r.Event)
            .Include(a => a.Registration)
                .ThenInclude(r => r.User)
            .Include(a => a.CheckedInByUser);
}
