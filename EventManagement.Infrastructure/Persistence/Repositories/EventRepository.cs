using System.Linq.Dynamic.Core;
using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class EventRepository : EfRepository<Event>, IEventRepository
{
    public EventRepository(AppDbContext dbContext) : base(dbContext)
    {
    }

    public Task<Event?> GetDetailsByIdAsync(
        Guid id,
        EventVisibilityContext visibility,
        CancellationToken cancellationToken = default)
    {
        return ApplyVisibilityFilter(DbSet.AsNoTracking(), visibility)
            .AsSplitQuery()
            .Include(e => e.Category)
            .Include(e => e.Organizer)
            .Include(e => e.Registrations)
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    public Task<PagedResultDto<Event>> SearchAsync(
        EventQueryParameters query,
        EventVisibilityContext visibility,
        CancellationToken cancellationToken = default)
    {
        var search = query.GetNormalizedSearch();
        var location = string.IsNullOrWhiteSpace(query.Location) ? null : query.Location.Trim();

        var eventsQuery = ApplyVisibilityFilter(DbSet.AsNoTracking(), visibility)
            .Include(e => e.Category)
            .Include(e => e.Organizer)
            .WhereIf(search is not null, e => e.Title.Contains(search!))
            .WhereIf(query.CategoryId.HasValue, e => e.CategoryId == query.CategoryId!.Value)
            .WhereIf(
                location is not null,
                e => e.VenueName.Contains(location!) ||
                     (e.City != null && e.City.Contains(location!)) ||
                     (e.Address != null && e.Address.Contains(location!)))
            .WhereIf(query.FromDateUtc.HasValue, e => e.StartAtUtc >= query.FromDateUtc!.Value)
            .WhereIf(query.ToDateUtc.HasValue, e => e.StartAtUtc <= query.ToDateUtc!.Value)
            .WhereIf(query.Status.HasValue, e => e.Status == query.Status!.Value)
            .OrderBy(string.IsNullOrWhiteSpace(query.SortBy) ? "CreatedAt desc" : query.SortBy);

        return eventsQuery.ToPagedResultAsync(query, cancellationToken);
    }

    public Task<bool> ExistsBySlugAsync(
        string slug,
        Guid? excludeEventId = null,
        CancellationToken cancellationToken = default)
    {
        return DbSet.AsNoTracking().AnyAsync(
            e => e.Slug == slug && (!excludeEventId.HasValue || e.Id != excludeEventId.Value),
            cancellationToken);
    }

    public Task<bool> HasRegistrationsAsync(Guid eventId, CancellationToken cancellationToken = default)
        => DbContext.Registrations.AsNoTracking().AnyAsync(r => r.EventId == eventId, cancellationToken);

    public Task<int> GetActiveRegistrationCountAsync(Guid eventId, CancellationToken cancellationToken = default)
        => DbContext.Registrations.AsNoTracking().CountAsync(
            r => r.EventId == eventId && r.Status != RegistrationStatus.Cancelled,
            cancellationToken);

    private static IQueryable<Event> ApplyVisibilityFilter(
        IQueryable<Event> query,
        EventVisibilityContext visibility)
    {
        if (visibility.IncludeAllStatuses)
        {
            return query;
        }

        if (visibility.ViewerOrganizerId.HasValue)
        {
            return query.Where(e => e.Status == EventStatus.Published || e.OrganizerId == visibility.ViewerOrganizerId.Value);
        }

        return query.Where(e => e.Status == EventStatus.Published);
    }
}
