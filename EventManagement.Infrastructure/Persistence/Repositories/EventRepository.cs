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
    private static readonly IReadOnlyDictionary<string, Func<IQueryable<Event>, bool, IOrderedQueryable<Event>>> SortMap =
        new Dictionary<string, Func<IQueryable<Event>, bool, IOrderedQueryable<Event>>>(StringComparer.OrdinalIgnoreCase)
        {
            ["title"] = (q, desc) => desc
                ? q.OrderByDescending(e => e.Title).ThenByDescending(e => e.StartAtUtc)
                : q.OrderBy(e => e.Title).ThenBy(e => e.StartAtUtc),
            ["price"] = (q, desc) => desc
                ? q.OrderByDescending(e => (double)e.TicketPrice).ThenByDescending(e => e.StartAtUtc)
                : q.OrderBy(e => (double)e.TicketPrice).ThenBy(e => e.StartAtUtc),
            ["ticketprice"] = (q, desc) => desc
                ? q.OrderByDescending(e => (double)e.TicketPrice).ThenByDescending(e => e.StartAtUtc)
                : q.OrderBy(e => (double)e.TicketPrice).ThenBy(e => e.StartAtUtc),
            ["createdat"] = (q, desc) => desc
                ? q.OrderByDescending(e => e.CreatedAt)
                : q.OrderBy(e => e.CreatedAt),
            ["capacity"] = (q, desc) => desc
                ? q.OrderByDescending(e => e.Capacity).ThenByDescending(e => e.StartAtUtc)
                : q.OrderBy(e => e.Capacity).ThenBy(e => e.StartAtUtc)
        };

    private static readonly Func<IQueryable<Event>, bool, IOrderedQueryable<Event>> DefaultSort =
        (q, desc) => desc
            ? q.OrderByDescending(e => e.StartAtUtc)
            : q.OrderBy(e => e.StartAtUtc);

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
        var eventsQuery = ApplyVisibilityFilter(DbSet.AsNoTracking(), visibility)
            .Include(e => e.Category)
            .Include(e => e.Organizer)
            .ApplySearch(query.Search, pattern => e => EF.Functions.Like(e.Title, pattern, QueryableExtensions.LikeEscapeChar));

        if (query.CategoryId.HasValue)
        {
            eventsQuery = eventsQuery.Where(e => e.CategoryId == query.CategoryId.Value);
        }

        eventsQuery = eventsQuery.ApplySearch(
            query.Location,
            locationPattern => e =>
                EF.Functions.Like(e.VenueName, locationPattern, QueryableExtensions.LikeEscapeChar) ||
                (e.City != null && EF.Functions.Like(e.City, locationPattern, QueryableExtensions.LikeEscapeChar)) ||
                (e.Address != null && EF.Functions.Like(e.Address, locationPattern, QueryableExtensions.LikeEscapeChar)));

        if (query.FromDateUtc.HasValue)
        {
            eventsQuery = eventsQuery.Where(e => e.StartAtUtc >= query.FromDateUtc.Value);
        }

        if (query.ToDateUtc.HasValue)
        {
            eventsQuery = eventsQuery.Where(e => e.StartAtUtc <= query.ToDateUtc.Value);
        }

        if (query.Status.HasValue)
        {
            eventsQuery = eventsQuery.Where(e => e.Status == query.Status.Value);
        }

        var orderedQuery = eventsQuery.ApplySorting(
            query.SortBy,
            query.IsDescending,
            SortMap,
            DefaultSort);

        return orderedQuery.ToPagedResultAsync(query, cancellationToken);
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
