using System.Linq.Expressions;
using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Attendance;
using EventManagement.Application.DTOs.Common;
using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class AttendanceRepository : EfRepository<Attendance>, IAttendanceRepository
{
    private static readonly Expression<Func<Attendance, AttendanceDto>> ToDto = a => new AttendanceDto
    {
        Id = a.Id,
        RegistrationId = a.RegistrationId,
        EventId = a.Registration.EventId,
        EventTitle = a.Registration.Event.Title,
        UserId = a.Registration.UserId,
        AttendeeFullName = a.Registration.User.FullName,
        AttendeeEmail = a.Registration.User.Email,
        TicketCode = a.Registration.TicketCode,
        RegistrationStatus = a.Registration.Status,
        Status = a.Status,
        CheckedInAtUtc = a.CheckedInAtUtc,
        CheckedOutAtUtc = a.CheckedOutAtUtc,
        CheckedInByUserId = a.CheckedInByUserId,
        CheckedInByName = a.CheckedInByUser != null ? a.CheckedInByUser.FullName : null,
        Notes = a.Notes
    };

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

    public Task<AttendanceDto?> GetDetailsByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => DbSet.AsNoTracking().Where(a => a.Id == id).Select(ToDto).FirstOrDefaultAsync(cancellationToken);

    public Task<PagedResultDto<AttendanceDto>> GetByEventAsync(
        Guid eventId,
        AttendanceQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var attendances = DbSet
            .AsNoTracking()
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
            .ToPagedResultAsync(query, ToDto, cancellationToken);
    }
}
