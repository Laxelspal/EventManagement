using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public sealed class EventService : IEventService
{
    private const long MaxImageSizeBytes = 5 * 1024 * 1024;

    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp"
    };

    private static readonly HashSet<string> AllowedImageContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/webp"
    };

    private readonly IEventRepository _eventRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEventImageStorage _eventImageStorage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public EventService(
        IEventRepository eventRepository,
        ICategoryRepository categoryRepository,
        ICurrentUserService currentUserService,
        IEventImageStorage eventImageStorage,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _eventRepository = eventRepository;
        _categoryRepository = categoryRepository;
        _currentUserService = currentUserService;
        _eventImageStorage = eventImageStorage;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<ServiceResult<PagedResultDto<EventListItemDto>>> SearchAsync(
        EventQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var normalized = new EventQueryParameters
        {
            Search = query.GetNormalizedSearch(),
            CategoryId = query.CategoryId,
            Location = string.IsNullOrWhiteSpace(query.Location) ? null : query.Location.Trim(),
            FromDateUtc = query.FromDateUtc,
            ToDateUtc = query.ToDateUtc,
            Status = query.Status,
            SortBy = query.GetNormalizedSortBy("startAt"),
            IsDescending = query.IsDescending,
            Skip = query.GetNormalizedSkip(),
            Take = query.GetNormalizedTake()
        };

        var visibility = GetReadVisibilityContext();
        var pagedResult = await _eventRepository.SearchAsync(normalized, visibility, cancellationToken);

        return ServiceResult<PagedResultDto<EventListItemDto>>.Ok(pagedResult);
    }

    public async Task<ServiceResult<EventDetailsDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var visibility = GetReadVisibilityContext();
        var details = await _eventRepository.GetDetailsByIdAsync(id, visibility, cancellationToken);
        if (details is null)
        {
            return ServiceResult<EventDetailsDto>.NotFound($"Event '{id}' was not found.");
        }

        return ServiceResult<EventDetailsDto>.Ok(details);
    }

    public async Task<ServiceResult<EventDetailsDto>> CreateAsync(
        CreateEventRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid organizerId)
        {
            return ServiceResult<EventDetailsDto>.Unauthorized("Authentication is required to create an event.");
        }

        var validationError = await ValidateEventRequestAsync(request, existingEvent: null, cancellationToken);
        if (validationError is not null)
        {
            return ServiceResult<EventDetailsDto>.BadRequest(validationError);
        }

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

        var detailsResult = await GetByIdAsync(entity.Id, cancellationToken);
        return detailsResult.IsSuccess
            ? ServiceResult<EventDetailsDto>.Created(detailsResult.Data!)
            : detailsResult;
    }

    public async Task<ServiceResult<EventDetailsDto>> UpdateAsync(
        Guid id,
        UpdateEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var existingEvent = await _eventRepository.GetByIdAsync(id, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult<EventDetailsDto>.NotFound($"Event '{id}' was not found.");
        }

        var authError = AuthorizeEventManagement<EventDetailsDto>(existingEvent);
        if (authError is not null)
        {
            return authError;
        }

        if (existingEvent.Status is EventStatus.Cancelled or EventStatus.Completed)
        {
            return ServiceResult<EventDetailsDto>.Conflict(
                $"Cannot update an event with status '{existingEvent.Status}'.");
        }

        var validationError = await ValidateEventRequestAsync(request, existingEvent, cancellationToken);
        if (validationError is not null)
        {
            return ServiceResult<EventDetailsDto>.BadRequest(validationError);
        }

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

    public async Task<ServiceResult<EventDetailsDto>> UpdateStatusAsync(
        Guid id,
        UpdateEventStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.Status))
        {
            return ServiceResult<EventDetailsDto>.BadRequest("Invalid event status.");
        }

        var existingEvent = await _eventRepository.GetByIdAsync(id, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult<EventDetailsDto>.NotFound($"Event '{id}' was not found.");
        }

        var authError = AuthorizeEventManagement<EventDetailsDto>(existingEvent);
        if (authError is not null)
        {
            return authError;
        }

        if (existingEvent.Status == request.Status)
        {
            return await GetByIdAsync(id, cancellationToken);
        }

        if (existingEvent.Status is EventStatus.Cancelled or EventStatus.Completed)
        {
            return ServiceResult<EventDetailsDto>.Conflict(
                $"Cannot change status of a {existingEvent.Status} event.");
        }

        if (existingEvent.Status == EventStatus.Draft && request.Status == EventStatus.Completed)
        {
            return ServiceResult<EventDetailsDto>.BadRequest(
                "A draft event must be published before it can be marked as completed.");
        }

        if (existingEvent.Status == EventStatus.Published && request.Status == EventStatus.Draft)
        {
            var activeRegistrations = await _eventRepository.GetActiveRegistrationCountAsync(id, cancellationToken);
            if (activeRegistrations > 0)
            {
                return ServiceResult<EventDetailsDto>.Conflict(
                    "Cannot revert a published event to draft while active registrations exist.");
            }
        }

        existingEvent.Status = request.Status;
        _eventRepository.Update(existingEvent);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    public async Task<ServiceResult> CancelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var existingEvent = await _eventRepository.GetByIdAsync(id, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult.NotFound($"Event '{id}' was not found.");
        }

        var authError = AuthorizeEventManagement(existingEvent);
        if (authError is not null)
        {
            return authError;
        }

        if (existingEvent.Status == EventStatus.Cancelled)
        {
            return ServiceResult.Conflict("Event is already cancelled.");
        }

        if (existingEvent.Status == EventStatus.Completed)
        {
            return ServiceResult.Conflict("Completed events cannot be cancelled.");
        }

        existingEvent.Status = EventStatus.Cancelled;
        _eventRepository.Update(existingEvent);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var existingEvent = await _eventRepository.GetByIdAsync(id, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult.NotFound($"Event '{id}' was not found.");
        }

        var authError = AuthorizeEventManagement(existingEvent);
        if (authError is not null)
        {
            return authError;
        }

        if (await _eventRepository.HasRegistrationsAsync(id, cancellationToken))
        {
            return ServiceResult.Conflict(
                "Cannot delete an event that has existing registrations. Cancel the event instead.");
        }

        var existingImageUrl = existingEvent.ImageUrl;
        _eventRepository.Remove(existingEvent);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _eventImageStorage.DeleteAsync(existingImageUrl, cancellationToken);
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult<EventDetailsDto>> UploadImageAsync(
        Guid id,
        EventImageUpload upload,
        CancellationToken cancellationToken = default)
    {
        var existingEvent = await _eventRepository.GetByIdAsync(id, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult<EventDetailsDto>.NotFound($"Event '{id}' was not found.");
        }

        var authError = AuthorizeEventManagement<EventDetailsDto>(existingEvent);
        if (authError is not null)
        {
            return authError;
        }

        if (existingEvent.Status is EventStatus.Cancelled or EventStatus.Completed)
        {
            return ServiceResult<EventDetailsDto>.Conflict(
                $"Cannot update the image of an event with status '{existingEvent.Status}'.");
        }

        var validationError = await ValidateImageUploadAsync(upload, cancellationToken);
        if (validationError is not null)
        {
            return ServiceResult<EventDetailsDto>.BadRequest(validationError);
        }

        var previousImageUrl = existingEvent.ImageUrl;
        var savedImageUrl = await _eventImageStorage.SaveAsync(upload, cancellationToken);

        try
        {
            existingEvent.ImageUrl = savedImageUrl;
            _eventRepository.Update(existingEvent);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await _eventImageStorage.DeleteAsync(savedImageUrl, CancellationToken.None);
            throw;
        }

        if (!string.IsNullOrWhiteSpace(previousImageUrl))
        {
            await _eventImageStorage.DeleteAsync(previousImageUrl, cancellationToken);
        }

        return await GetByIdAsync(id, cancellationToken);
    }

    public async Task<ServiceResult<EventDetailsDto>> DeleteImageAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var existingEvent = await _eventRepository.GetByIdAsync(id, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult<EventDetailsDto>.NotFound($"Event '{id}' was not found.");
        }

        var authError = AuthorizeEventManagement<EventDetailsDto>(existingEvent);
        if (authError is not null)
        {
            return authError;
        }

        if (existingEvent.Status is EventStatus.Cancelled or EventStatus.Completed)
        {
            return ServiceResult<EventDetailsDto>.Conflict(
                $"Cannot remove the image of an event with status '{existingEvent.Status}'.");
        }

        var previousImageUrl = existingEvent.ImageUrl;
        if (!string.IsNullOrWhiteSpace(previousImageUrl))
        {
            existingEvent.ImageUrl = null;
            _eventRepository.Update(existingEvent);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _eventImageStorage.DeleteAsync(previousImageUrl, cancellationToken);
        }

        return await GetByIdAsync(id, cancellationToken);
    }

    private static async Task<string?> ValidateImageUploadAsync(
        EventImageUpload upload,
        CancellationToken cancellationToken)
    {
        if (upload.Length <= 0)
        {
            return "An image file is required.";
        }

        if (upload.Length > MaxImageSizeBytes)
        {
            return "Event image must be 5 MB or smaller.";
        }

        var extension = Path.GetExtension(upload.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedImageExtensions.Contains(extension))
        {
            return "Only JPG, JPEG, PNG, and WEBP images are allowed.";
        }

        if (string.IsNullOrWhiteSpace(upload.ContentType) || !AllowedImageContentTypes.Contains(upload.ContentType))
        {
            return "Invalid image content type. Only JPG, PNG, and WEBP are allowed.";
        }

        var header = new byte[12];
        var bytesRead = await upload.Content.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        if (upload.Content.CanSeek)
        {
            upload.Content.Position = 0;
        }

        if (!HasValidImageSignature(header, bytesRead, extension))
        {
            return "Uploaded file content does not match a valid JPG, PNG, or WEBP image.";
        }

        return null;
    }

    private static bool HasValidImageSignature(byte[] header, int bytesRead, string extension)
    {
        var ext = extension.ToLowerInvariant();
        return ext switch
        {
            ".jpg" or ".jpeg" => bytesRead >= 3 &&
                header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".png" => bytesRead >= 8 &&
                header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
            ".webp" => bytesRead >= 12 &&
                header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
            _ => false
        };
    }

    private EventVisibilityContext GetReadVisibilityContext()
    {
        var currentUserId = _currentUserService.UserId;

        if (_currentUserService.IsInRole(nameof(UserRole.Admin)))
        {
            return new EventVisibilityContext(null, IncludeAllStatuses: true, CurrentUserId: currentUserId);
        }

        if (_currentUserService.IsInRole(nameof(UserRole.Organizer)) && currentUserId is Guid organizerId)
        {
            return new EventVisibilityContext(organizerId, IncludeAllStatuses: false, CurrentUserId: currentUserId);
        }

        return new EventVisibilityContext(null, IncludeAllStatuses: false, CurrentUserId: currentUserId);
    }

    private ServiceResult? AuthorizeEventManagement(Event existingEvent)
    {
        if (_currentUserService.UserId is not Guid currentUserId)
        {
            return ServiceResult.Unauthorized("Authentication is required.");
        }

        if (_currentUserService.IsInRole(nameof(UserRole.Admin)))
        {
            return null;
        }

        if (_currentUserService.IsInRole(nameof(UserRole.Organizer)) &&
            existingEvent.OrganizerId == currentUserId)
        {
            return null;
        }

        return ServiceResult.Forbidden("You do not have permission to manage this event.");
    }

    private ServiceResult<T>? AuthorizeEventManagement<T>(Event existingEvent)
    {
        var authError = AuthorizeEventManagement(existingEvent);
        if (authError is null)
        {
            return null;
        }

        return authError.StatusCode == 401
            ? ServiceResult<T>.Unauthorized(authError.Error!)
            : ServiceResult<T>.Forbidden(authError.Error!);
    }

    private async Task<string?> ValidateEventRequestAsync(
        EventWriteRequest request,
        Event? existingEvent,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            errors.Add("Event title is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            errors.Add("Event description is required.");
        }

        if (!request.IsOnline && string.IsNullOrWhiteSpace(request.VenueName))
        {
            errors.Add("Venue name is required for in-person events.");
        }

        if (request.IsOnline && string.IsNullOrWhiteSpace(request.OnlineUrl))
        {
            errors.Add("Online URL is required for online events.");
        }

        if (request.EndAtUtc <= request.StartAtUtc)
        {
            errors.Add("EndAtUtc must be after StartAtUtc.");
        }

        if (existingEvent is null && request.StartAtUtc <= utcNow)
        {
            errors.Add("StartAtUtc must be in the future.");
        }

        if (request.RegistrationStartAtUtc.HasValue != request.RegistrationEndAtUtc.HasValue)
        {
            errors.Add("Both RegistrationStartAtUtc and RegistrationEndAtUtc must be specified together.");
        }
        else if (request.RegistrationStartAtUtc.HasValue && request.RegistrationEndAtUtc.HasValue)
        {
            if (request.RegistrationEndAtUtc.Value <= request.RegistrationStartAtUtc.Value)
            {
                errors.Add("RegistrationEndAtUtc must be after RegistrationStartAtUtc.");
            }

            if (request.RegistrationEndAtUtc.Value > request.StartAtUtc)
            {
                errors.Add("RegistrationEndAtUtc cannot be after StartAtUtc.");
            }
        }

        if (request.Capacity <= 0)
        {
            errors.Add("Capacity must be greater than zero.");
        }
        else if (existingEvent is not null)
        {
            var activeRegistrations = await _eventRepository.GetActiveRegistrationCountAsync(
                existingEvent.Id,
                cancellationToken);

            if (request.Capacity < activeRegistrations)
            {
                errors.Add($"Capacity cannot be reduced below active registration count ({activeRegistrations}).");
            }
        }

        if (request.TicketPrice < 0)
        {
            errors.Add("TicketPrice cannot be negative.");
        }

        var currency = NormalizeCurrency(request.Currency);
        if (currency.Length != 3)
        {
            errors.Add("Currency must be a 3-letter ISO code.");
        }

        if (request.Status == EventStatus.Cancelled)
        {
            errors.Add("Use the cancel endpoint to cancel an event.");
        }
        else if (existingEvent is null && request.Status == EventStatus.Completed)
        {
            errors.Add("Cannot create an event directly in Completed status.");
        }

        var category = await _categoryRepository.GetByIdAsync(request.CategoryId, cancellationToken);
        if (category is null || !category.IsActive)
        {
            errors.Add("Selected category does not exist or is inactive.");
        }

        return errors.Count > 0 ? string.Join(" ", errors) : null;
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
}
