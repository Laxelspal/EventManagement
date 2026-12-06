using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public sealed class EventService : IEventService
{
    private readonly IEventRepository _eventRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly IRepository<User> _userRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public EventService(
        IEventRepository eventRepository,
        ICategoryRepository categoryRepository,
        IRepository<User> userRepository,
        ICurrentUserService currentUserService,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _eventRepository = eventRepository;
        _categoryRepository = categoryRepository;
        _userRepository = userRepository;
        _currentUserService = currentUserService;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<PagedResult<EventListItemDto>> SearchAsync(
        EventQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var normalized = new EventQueryParameters
        {
            Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            CategoryId = query.CategoryId,
            Location = string.IsNullOrWhiteSpace(query.Location) ? null : query.Location.Trim(),
            FromDateUtc = query.FromDateUtc,
            ToDateUtc = query.ToDateUtc,
            Status = query.Status,
            SortBy = string.IsNullOrWhiteSpace(query.SortBy) ? "startAt" : query.SortBy.Trim(),
            SortDirection = string.IsNullOrWhiteSpace(query.SortDirection) ? "asc" : query.SortDirection.Trim(),
            PageNumber = Math.Max(1, query.PageNumber),
            PageSize = Math.Clamp(query.PageSize, 1, 100)
        };

        var (viewerOrganizerId, includeAllStatuses) = GetReadVisibilityContext();
        return await _eventRepository.SearchAsync(normalized, viewerOrganizerId, includeAllStatuses, cancellationToken);
    }

    public async Task<EventDetailsDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var (viewerOrganizerId, includeAllStatuses) = GetReadVisibilityContext();
        return await _eventRepository.GetDetailsByIdAsync(id, viewerOrganizerId, includeAllStatuses, cancellationToken)
            ?? throw new NotFoundException($"Event '{id}' was not found.");
    }

    public async Task<EventDetailsDto> CreateAsync(
        CreateEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var organizerId = RequireAuthorizedManagerId();
        var organizer = await _userRepository.GetByIdAsync(organizerId, cancellationToken);
        if (organizer is null || !organizer.IsActive)
        {
            throw new ForbiddenException("Only active users can organize events.");
        }

        await ValidateEventRequestAsync(request, existingEvent: null, cancellationToken);

        var title = request.Title.Trim();
        var slug = await GenerateUniqueSlugAsync(title, excludeEventId: null, cancellationToken);
        var venueName = NormalizeVenueName(request.VenueName, request.IsOnline);
        var currency = NormalizeCurrency(request.Currency);

        var entity = new Event
        {
            CategoryId = request.CategoryId,
            OrganizerId = organizerId,
            Title = title,
            Slug = slug,
            Description = request.Description.Trim(),
            VenueName = venueName,
            Address = TrimOrNull(request.Address),
            City = TrimOrNull(request.City),
            IsOnline = request.IsOnline,
            OnlineUrl = TrimOrNull(request.OnlineUrl),
            StartAtUtc = request.StartAtUtc,
            EndAtUtc = request.EndAtUtc,
            RegistrationStartAtUtc = request.RegistrationStartAtUtc,
            RegistrationEndAtUtc = request.RegistrationEndAtUtc,
            Capacity = request.Capacity,
            TicketPrice = request.TicketPrice,
            Currency = currency,
            Status = request.Status ?? EventStatus.Draft
        };

        await _eventRepository.AddAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(entity.Id, cancellationToken);
    }

    public async Task<EventDetailsDto> UpdateAsync(
        Guid id,
        UpdateEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = RequireAuthorizedManagerId();
        var existingEvent = await _eventRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Event '{id}' was not found.");

        EnsureCanManageEvent(existingEvent, currentUserId);

        if (existingEvent.Status is EventStatus.Cancelled or EventStatus.Completed)
        {
            throw new ConflictException($"Cannot update an event with status '{existingEvent.Status}'.");
        }

        await ValidateEventRequestAsync(request, existingEvent, cancellationToken);

        var title = request.Title.Trim();
        if (!string.Equals(existingEvent.Title, title, StringComparison.Ordinal))
        {
            existingEvent.Slug = await GenerateUniqueSlugAsync(title, excludeEventId: id, cancellationToken);
        }

        existingEvent.CategoryId = request.CategoryId;
        existingEvent.Title = title;
        existingEvent.Description = request.Description.Trim();
        existingEvent.VenueName = NormalizeVenueName(request.VenueName, request.IsOnline);
        existingEvent.Address = TrimOrNull(request.Address);
        existingEvent.City = TrimOrNull(request.City);
        existingEvent.IsOnline = request.IsOnline;
        existingEvent.OnlineUrl = TrimOrNull(request.OnlineUrl);
        existingEvent.StartAtUtc = request.StartAtUtc;
        existingEvent.EndAtUtc = request.EndAtUtc;
        existingEvent.RegistrationStartAtUtc = request.RegistrationStartAtUtc;
        existingEvent.RegistrationEndAtUtc = request.RegistrationEndAtUtc;
        existingEvent.Capacity = request.Capacity;
        existingEvent.TicketPrice = request.TicketPrice;
        existingEvent.Currency = NormalizeCurrency(request.Currency);

        if (request.Status.HasValue)
        {
            existingEvent.Status = request.Status.Value;
        }

        _eventRepository.Update(existingEvent);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    public async Task CancelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var currentUserId = RequireAuthorizedManagerId();
        var existingEvent = await _eventRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Event '{id}' was not found.");

        EnsureCanManageEvent(existingEvent, currentUserId);

        if (existingEvent.Status == EventStatus.Cancelled)
        {
            throw new ConflictException("Event is already cancelled.");
        }

        if (existingEvent.Status == EventStatus.Completed)
        {
            throw new ConflictException("Completed events cannot be cancelled.");
        }

        existingEvent.Status = EventStatus.Cancelled;
        _eventRepository.Update(existingEvent);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var currentUserId = RequireAuthorizedManagerId();
        var existingEvent = await _eventRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Event '{id}' was not found.");

        EnsureCanManageEvent(existingEvent, currentUserId);

        if (await _eventRepository.HasRegistrationsAsync(id, cancellationToken))
        {
            throw new ConflictException("Cannot delete an event that has existing registrations. Cancel the event instead.");
        }

        _eventRepository.Remove(existingEvent);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private (Guid? ViewerOrganizerId, bool IncludeAllStatuses) GetReadVisibilityContext()
    {
        if (_currentUserService.IsInRole(nameof(UserRole.Admin)))
        {
            return (null, true);
        }

        if (_currentUserService.IsInRole(nameof(UserRole.Organizer)))
        {
            return (_currentUserService.UserId, false);
        }

        return (null, false);
    }

    private Guid RequireAuthorizedManagerId()
    {
        var userId = _currentUserService.UserId
            ?? throw new UnauthorizedException("Authenticated user identifier claim is required.");

        var isAdmin = _currentUserService.IsInRole(nameof(UserRole.Admin));
        var isOrganizer = _currentUserService.IsInRole(nameof(UserRole.Organizer));
        if (!isAdmin && !isOrganizer)
        {
            throw new ForbiddenException("Only Admins and Organizers can manage events.");
        }

        return userId;
    }

    private void EnsureCanManageEvent(Event existingEvent, Guid currentUserId)
    {
        if (_currentUserService.IsInRole(nameof(UserRole.Admin)))
        {
            return;
        }

        if (existingEvent.OrganizerId != currentUserId)
        {
            throw new ForbiddenException("Organizers can only manage their own events.");
        }
    }

    private async Task ValidateEventRequestAsync(
        EventWriteRequest request,
        Event? existingEvent,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, List<string>>();
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            AddError(errors, nameof(request.Title), "Event title is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            AddError(errors, nameof(request.Description), "Event description is required.");
        }

        if (!request.IsOnline && string.IsNullOrWhiteSpace(request.VenueName))
        {
            AddError(errors, nameof(request.VenueName), "Venue name is required for in-person events.");
        }

        if (request.IsOnline && string.IsNullOrWhiteSpace(request.OnlineUrl))
        {
            AddError(errors, nameof(request.OnlineUrl), "Online URL is required for online events.");
        }

        if (request.EndAtUtc <= request.StartAtUtc)
        {
            AddError(errors, nameof(request.EndAtUtc), "EndAtUtc must be after StartAtUtc.");
        }

        if (existingEvent is null && request.StartAtUtc <= utcNow)
        {
            AddError(errors, nameof(request.StartAtUtc), "StartAtUtc must be in the future.");
        }

        if (request.RegistrationStartAtUtc.HasValue != request.RegistrationEndAtUtc.HasValue)
        {
            AddError(
                errors,
                nameof(request.RegistrationStartAtUtc),
                "Both RegistrationStartAtUtc and RegistrationEndAtUtc must be specified together.");
        }
        else if (request.RegistrationStartAtUtc.HasValue && request.RegistrationEndAtUtc.HasValue)
        {
            if (request.RegistrationEndAtUtc.Value <= request.RegistrationStartAtUtc.Value)
            {
                AddError(
                    errors,
                    nameof(request.RegistrationEndAtUtc),
                    "RegistrationEndAtUtc must be after RegistrationStartAtUtc.");
            }

            if (request.RegistrationEndAtUtc.Value > request.StartAtUtc)
            {
                AddError(
                    errors,
                    nameof(request.RegistrationEndAtUtc),
                    "RegistrationEndAtUtc cannot be after StartAtUtc.");
            }
        }

        if (request.Capacity <= 0)
        {
            AddError(errors, nameof(request.Capacity), "Capacity must be greater than zero.");
        }
        else if (existingEvent is not null)
        {
            var activeRegistrations = await _eventRepository.GetActiveRegistrationCountAsync(
                existingEvent.Id,
                cancellationToken);

            if (request.Capacity < activeRegistrations)
            {
                AddError(
                    errors,
                    nameof(request.Capacity),
                    $"Capacity cannot be reduced below active registration count ({activeRegistrations}).");
            }
        }

        if (request.TicketPrice < 0)
        {
            AddError(errors, nameof(request.TicketPrice), "TicketPrice cannot be negative.");
        }

        var currency = NormalizeCurrency(request.Currency);
        if (currency.Length != 3)
        {
            AddError(errors, nameof(request.Currency), "Currency must be a 3-letter ISO code.");
        }

        if (request.Status == EventStatus.Cancelled)
        {
            AddError(errors, nameof(request.Status), "Use the cancel endpoint to cancel an event.");
        }
        else if (existingEvent is null && request.Status == EventStatus.Completed)
        {
            AddError(errors, nameof(request.Status), "Cannot create an event directly in Completed status.");
        }

        var category = await _categoryRepository.GetByIdAsync(request.CategoryId, cancellationToken);
        if (category is null || !category.IsActive)
        {
            AddError(errors, nameof(request.CategoryId), "Selected category does not exist or is inactive.");
        }

        if (errors.Count > 0)
        {
            throw new BusinessValidationException(
                errors.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.ToArray()));
        }
    }

    private async Task<string> GenerateUniqueSlugAsync(
        string title,
        Guid? excludeEventId,
        CancellationToken cancellationToken)
    {
        var baseSlug = SlugGenerator.ToSlug(title);
        if (string.IsNullOrWhiteSpace(baseSlug))
        {
            baseSlug = "event";
        }

        var candidate = baseSlug;
        var counter = 2;
        while (await _eventRepository.ExistsBySlugAsync(candidate, excludeEventId, cancellationToken))
        {
            candidate = $"{baseSlug}-{counter}";
            counter++;
        }

        return candidate;
    }

    private static string NormalizeVenueName(string venueName, bool isOnline)
        => string.IsNullOrWhiteSpace(venueName) && isOnline ? "Online" : venueName.Trim();

    private static string NormalizeCurrency(string? currency)
        => string.IsNullOrWhiteSpace(currency) ? "USD" : currency.Trim().ToUpperInvariant();

    private static string? TrimOrNull(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void AddError(Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var list))
        {
            list = new List<string>();
            errors[key] = list;
        }

        list.Add(message);
    }
}
