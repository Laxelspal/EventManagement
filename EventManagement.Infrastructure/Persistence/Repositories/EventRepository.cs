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

    public async Task<EventDetailsDto?> GetDetailsByIdAsync(
        Guid id,
        EventVisibilityContext visibility,
        CancellationToken cancellationToken = default)
    {
        var eventsQuery = ApplyVisibilityFilter(DbSet.AsNoTracking(), visibility);

        var row = await eventsQuery
            .Where(e => e.Id == id)
            .Select(e => new
            {
                e.Id,
                e.Title,
                e.Slug,
                e.Description,
                e.VenueName,
                e.Address,
                e.City,
                e.IsOnline,
                e.OnlineUrl,
                e.ImageUrl,
                e.StartAtUtc,
                e.EndAtUtc,
                e.RegistrationStartAtUtc,
                e.RegistrationEndAtUtc,
                e.Capacity,
                RegisteredCount = e.Registrations.Count(r => r.Status != RegistrationStatus.Cancelled),
                e.TicketPrice,
                e.Currency,
                e.Status,
                e.CreatedAt,
                e.LastModifiedAt,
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

        if (row is null)
        {
            return null;
        }

        CurrentUserEventRegistrationDto? currentUserRegistration = null;
        if (visibility.CurrentUserId is Guid currentUserId)
        {
            currentUserRegistration = await DbContext.Registrations
                .AsNoTracking()
                .Where(r =>
                    r.EventId == id &&
                    r.UserId == currentUserId &&
                    r.Status != RegistrationStatus.Cancelled)
                .OrderByDescending(r => r.RegisteredAtUtc)
                .Select(r => new CurrentUserEventRegistrationDto
                {
                    Id = r.Id,
                    TicketCode = r.TicketCode,
                    UnitPrice = r.UnitPrice,
                    Status = r.Status,
                    RegisteredAtUtc = r.RegisteredAtUtc
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        return new EventDetailsDto
        {
            Id = row.Id,
            Title = row.Title,
            Slug = row.Slug,
            Description = row.Description,
            VenueName = row.VenueName,
            Address = row.Address,
            City = row.City,
            IsOnline = row.IsOnline,
            OnlineUrl = row.OnlineUrl,
            ImageUrl = row.ImageUrl,
            StartAtUtc = row.StartAtUtc,
            EndAtUtc = row.EndAtUtc,
            RegistrationStartAtUtc = row.RegistrationStartAtUtc,
            RegistrationEndAtUtc = row.RegistrationEndAtUtc,
            Capacity = row.Capacity,
            RegisteredCount = row.RegisteredCount,
            RemainingCapacity = Math.Max(0, row.Capacity - row.RegisteredCount),
            IsCurrentUserRegistered = currentUserRegistration is not null,
            CurrentUserRegistration = currentUserRegistration,
            TicketPrice = row.TicketPrice,
            Currency = row.Currency,
            Status = row.Status,
            CreatedAt = row.CreatedAt,
            LastModifiedAt = row.LastModifiedAt,
            Category = row.Category,
            Organizer = row.Organizer
        };
    }

    public Task<PagedResultDto<EventListItemDto>> SearchAsync(
        EventQueryParameters query,
        EventVisibilityContext visibility,
        CancellationToken cancellationToken = default)
    {
        var eventsQuery = ApplyVisibilityFilter(DbSet.AsNoTracking(), visibility)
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

        return orderedQuery.ToPagedResultAsync(
            query,
            e => new EventListItemDto
            {
                Id = e.Id,
                Title = e.Title,
                Slug = e.Slug,
                VenueName = e.VenueName,
                City = e.City,
                IsOnline = e.IsOnline,
                ImageUrl = e.ImageUrl,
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
            },
            cancellationToken);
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
