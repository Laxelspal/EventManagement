using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class EventRepository : EfRepository<Event>, IEventRepository
{
    public EventRepository(AppDbContext dbContext) : base(dbContext)
    {
    }

    public Task<EventDetailsDto?> GetDetailsByIdAsync(
        Guid id,
        Guid? viewerOrganizerId,
        bool includeAllStatuses,
        CancellationToken cancellationToken = default)
    {
        var eventsQuery = ApplyVisibilityFilter(DbSet.AsNoTracking(), viewerOrganizerId, includeAllStatuses);

        return eventsQuery
            .Where(e => e.Id == id)
            .Select(e => new EventDetailsDto
            {
                Id = e.Id,
                Title = e.Title,
                Slug = e.Slug,
                Description = e.Description,
                VenueName = e.VenueName,
                Address = e.Address,
                City = e.City,
                IsOnline = e.IsOnline,
                OnlineUrl = e.OnlineUrl,
                StartAtUtc = e.StartAtUtc,
                EndAtUtc = e.EndAtUtc,
                RegistrationStartAtUtc = e.RegistrationStartAtUtc,
                RegistrationEndAtUtc = e.RegistrationEndAtUtc,
                Capacity = e.Capacity,
                TicketPrice = e.TicketPrice,
                Currency = e.Currency,
                Status = e.Status,
                CreatedAt = e.CreatedAt,
                LastModifiedAt = e.LastModifiedAt,
                Category = new EventCategoryDto
                {
                    Id = e.Category.Id,
                    Name = e.Category.Name,
                    Slug = e.Category.Slug,
                    IsActive = e.Category.IsActive
                },
                Organizer = new EventOrganizerDto
                {
                    Id = e.Organizer.Id,
                    FullName = e.Organizer.FullName,
                    Email = e.Organizer.Email
                }
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<PagedResult<EventListItemDto>> SearchAsync(
        EventQueryParameters query,
        Guid? viewerOrganizerId,
        bool includeAllStatuses,
        CancellationToken cancellationToken = default)
    {
        var eventsQuery = ApplyVisibilityFilter(DbSet.AsNoTracking(), viewerOrganizerId, includeAllStatuses);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{EscapeLikePattern(query.Search)}%";
            eventsQuery = eventsQuery.Where(e => EF.Functions.Like(e.Title, pattern));
        }

        if (query.CategoryId.HasValue)
        {
            eventsQuery = eventsQuery.Where(e => e.CategoryId == query.CategoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Location))
        {
            var locationPattern = $"%{EscapeLikePattern(query.Location)}%";
            eventsQuery = eventsQuery.Where(e =>
                EF.Functions.Like(e.VenueName, locationPattern) ||
                (e.City != null && EF.Functions.Like(e.City, locationPattern)) ||
                (e.Address != null && EF.Functions.Like(e.Address, locationPattern)));
        }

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

        var totalCount = await eventsQuery.CountAsync(cancellationToken);

        eventsQuery = ApplySorting(eventsQuery, query.SortBy, query.SortDirection);

        var items = await eventsQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(e => new EventListItemDto
            {
                Id = e.Id,
                Title = e.Title,
                Slug = e.Slug,
                VenueName = e.VenueName,
                City = e.City,
                IsOnline = e.IsOnline,
                StartAtUtc = e.StartAtUtc,
                EndAtUtc = e.EndAtUtc,
                RegistrationStartAtUtc = e.RegistrationStartAtUtc,
                RegistrationEndAtUtc = e.RegistrationEndAtUtc,
                Capacity = e.Capacity,
                TicketPrice = e.TicketPrice,
                Currency = e.Currency,
                Status = e.Status,
                CategoryId = e.CategoryId,
                CategoryName = e.Category.Name,
                OrganizerId = e.OrganizerId,
                OrganizerName = e.Organizer.FullName,
                CreatedAt = e.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<EventListItemDto>
        {
            Items = items,
            PageNumber = query.PageNumber,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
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
        Guid? viewerOrganizerId,
        bool includeAllStatuses)
    {
        if (includeAllStatuses)
        {
            return query;
        }

        if (viewerOrganizerId.HasValue)
        {
            return query.Where(e => e.Status == EventStatus.Published || e.OrganizerId == viewerOrganizerId.Value);
        }

        return query.Where(e => e.Status == EventStatus.Published);
    }

    private static IQueryable<Event> ApplySorting(
        IQueryable<Event> query,
        string? sortBy,
        string? sortDirection)
    {
        var isDescending = string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase);

        return (sortBy?.ToLowerInvariant(), isDescending) switch
        {
            ("title", false) => query.OrderBy(e => e.Title).ThenBy(e => e.StartAtUtc),
            ("title", true) => query.OrderByDescending(e => e.Title).ThenByDescending(e => e.StartAtUtc),
            ("price", false) or ("ticketprice", false) => query.OrderBy(e => (double)e.TicketPrice).ThenBy(e => e.StartAtUtc),
            ("price", true) or ("ticketprice", true) => query.OrderByDescending(e => (double)e.TicketPrice).ThenByDescending(e => e.StartAtUtc),
            ("createdat", false) => query.OrderBy(e => e.CreatedAt),
            ("createdat", true) => query.OrderByDescending(e => e.CreatedAt),
            ("capacity", false) => query.OrderBy(e => e.Capacity).ThenBy(e => e.StartAtUtc),
            ("capacity", true) => query.OrderByDescending(e => e.Capacity).ThenByDescending(e => e.StartAtUtc),
            (_, true) => query.OrderByDescending(e => e.StartAtUtc),
            _ => query.OrderBy(e => e.StartAtUtc)
        };
    }

    private static string EscapeLikePattern(string input)
        => input.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
