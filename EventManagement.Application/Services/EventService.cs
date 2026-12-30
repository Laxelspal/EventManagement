using AutoMapper;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.Mappings;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Domain.Inputs;

namespace EventManagement.Application.Services;

public sealed class EventService : IEventService
{
    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        EventConstants.JpgExtension,
        EventConstants.JpegExtension,
        EventConstants.PngExtension,
        EventConstants.WebpExtension
    };

    private static readonly HashSet<string> AllowedImageContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        EventConstants.JpegMimeType,
        EventConstants.JpgMimeType,
        EventConstants.PngMimeType,
        EventConstants.WebpMimeType
    };

    private readonly IEventRepository _eventRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEventImageStorage _eventImageStorage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly IMapper _mapper;

    public EventService(
        IEventRepository eventRepository,
        ICategoryRepository categoryRepository,
        ICurrentUserService currentUserService,
        IEventImageStorage eventImageStorage,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        IMapper mapper)
    {
        _eventRepository = eventRepository;
        _categoryRepository = categoryRepository;
        _currentUserService = currentUserService;
        _eventImageStorage = eventImageStorage;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _mapper = mapper;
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
            SortBy = query.GetNormalizedSortBy(EventConstants.DefaultSortBy),
            IsDescending = query.IsDescending,
            Skip = query.GetNormalizedSkip(),
            Take = query.GetNormalizedTake()
        };

        var visibility = GetReadVisibilityContext();
        var pagedEvents = await _eventRepository.SearchAsync(normalized, visibility, cancellationToken);

        return ServiceResult<PagedResultDto<EventListItemDto>>.Ok(
            _mapper.Map<PagedResultDto<EventListItemDto>>(pagedEvents));
    }

    public async Task<ServiceResult<EventDetailsDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var visibility = GetReadVisibilityContext();
        var entity = await _eventRepository.GetDetailsByIdAsync(id, visibility, cancellationToken);
        if (entity is null)
        {
            return ServiceResult<EventDetailsDto>.NotFound(string.Format(EventConstants.Errors.NotFoundFormat, id));
        }

        var details = _mapper.Map<EventDetailsDto>(entity, opts =>
            opts.Items[MappingProfile.CurrentUserIdContextKey] = visibility.CurrentUserId);

        return ServiceResult<EventDetailsDto>.Ok(details);
    }

    public async Task<ServiceResult<EventDetailsDto>> CreateAsync(
        CreateEventRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid organizerId)
        {
            return ServiceResult<EventDetailsDto>.Unauthorized(EventConstants.Errors.CreateAuthRequired);
        }

        var validationErrors = await ValidateEventRequestAsync(request, existingEvent: null, cancellationToken);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<EventDetailsDto>.BadRequest(string.Join(" ", validationErrors));
        }

        var input = _mapper.Map<CreateEventInput>(request);
        NormalizeEventInput(input);
        input.OrganizerId = organizerId;
        input.Slug = await GenerateUniqueSlugAsync(input.Title, excludeEventId: null, cancellationToken);

        var entity = _mapper.Map<Event>(input);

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
            return ServiceResult<EventDetailsDto>.NotFound(string.Format(EventConstants.Errors.NotFoundFormat, id));
        }

        var authError = AuthorizeEventManagement<EventDetailsDto>(existingEvent);
        if (authError is not null)
        {
            return authError;
        }

        if (existingEvent.Status is EventStatus.Cancelled or EventStatus.Completed)
        {
            return ServiceResult<EventDetailsDto>.Conflict(
                string.Format(EventConstants.Errors.CannotUpdateWithStatusFormat, existingEvent.Status));
        }

        var validationErrors = await ValidateEventRequestAsync(request, existingEvent, cancellationToken);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<EventDetailsDto>.BadRequest(string.Join(" ", validationErrors));
        }

        var input = _mapper.Map<UpdateEventInput>(request);
        NormalizeEventInput(input);
        if (!string.Equals(existingEvent.Title, input.Title, StringComparison.Ordinal))
        {
            input.Slug = await GenerateUniqueSlugAsync(input.Title, excludeEventId: id, cancellationToken);
        }

        _mapper.Map(input, existingEvent);

        _eventRepository.Update(existingEvent);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    public async Task<ServiceResult<EventDetailsDto>> UpdateStatusAsync(
        Guid id,
        UpdateEventStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = ValidateUpdateStatusRequest(request);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<EventDetailsDto>.BadRequest(string.Join(" ", validationErrors));
        }

        var existingEvent = await _eventRepository.GetByIdAsync(id, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult<EventDetailsDto>.NotFound(string.Format(EventConstants.Errors.NotFoundFormat, id));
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
                string.Format(EventConstants.Errors.CannotChangeStatusFormat, existingEvent.Status));
        }

        if (existingEvent.Status == EventStatus.Draft && request.Status == EventStatus.Completed)
        {
            return ServiceResult<EventDetailsDto>.BadRequest(
                EventConstants.Errors.DraftMustBePublishedBeforeCompleted);
        }

        if (existingEvent.Status == EventStatus.Published && request.Status == EventStatus.Draft)
        {
            var activeRegistrations = await _eventRepository.GetActiveRegistrationCountAsync(id, cancellationToken);
            if (activeRegistrations > 0)
            {
                return ServiceResult<EventDetailsDto>.Conflict(
                    EventConstants.Errors.CannotRevertPublishedWithActiveRegistrations);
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
            return ServiceResult.NotFound(string.Format(EventConstants.Errors.NotFoundFormat, id));
        }

        var authError = AuthorizeEventManagement(existingEvent);
        if (authError is not null)
        {
            return authError;
        }

        if (existingEvent.Status == EventStatus.Cancelled)
        {
            return ServiceResult.Conflict(EventConstants.Errors.AlreadyCancelled);
        }

        if (existingEvent.Status == EventStatus.Completed)
        {
            return ServiceResult.Conflict(EventConstants.Errors.CannotCancelCompleted);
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
            return ServiceResult.NotFound(string.Format(EventConstants.Errors.NotFoundFormat, id));
        }

        var authError = AuthorizeEventManagement(existingEvent);
        if (authError is not null)
        {
            return authError;
        }

        if (await _eventRepository.HasRegistrationsAsync(id, cancellationToken))
        {
            return ServiceResult.Conflict(EventConstants.Errors.CannotDeleteWithRegistrations);
        }

        string? existingImagePublicId = existingEvent.ImagePublicId;
        _eventRepository.Remove(existingEvent);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(existingImagePublicId))
        {
            await _eventImageStorage.DeleteAsync(existingImagePublicId, cancellationToken);
        }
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
            return ServiceResult<EventDetailsDto>.NotFound(string.Format(EventConstants.Errors.NotFoundFormat, id));
        }

        var authError = AuthorizeEventManagement<EventDetailsDto>(existingEvent);
        if (authError is not null)
        {
            return authError;
        }

        if (existingEvent.Status is EventStatus.Cancelled or EventStatus.Completed)
        {
            return ServiceResult<EventDetailsDto>.Conflict(
                string.Format(EventConstants.Errors.CannotUpdateImageWithStatusFormat, existingEvent.Status));
        }

        var validationErrors = await ValidateImageUploadAsync(upload, cancellationToken);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<EventDetailsDto>.BadRequest(string.Join(" ", validationErrors));
        }

        string? previousImagePublicId = existingEvent.ImagePublicId;
        EventImageUploadResult uploadResult = await _eventImageStorage.SaveAsync(upload, cancellationToken);

        try
        {
            existingEvent.ImageUrl = uploadResult.ImageUrl;
            existingEvent.ImagePublicId = uploadResult.PublicId;
            _eventRepository.Update(existingEvent);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await _eventImageStorage.DeleteAsync(uploadResult.PublicId, CancellationToken.None);
            throw;
        }

        if (!string.IsNullOrWhiteSpace(previousImagePublicId))
        {
            await _eventImageStorage.DeleteAsync(previousImagePublicId, cancellationToken);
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
            return ServiceResult<EventDetailsDto>.NotFound(string.Format(EventConstants.Errors.NotFoundFormat, id));
        }

        var authError = AuthorizeEventManagement<EventDetailsDto>(existingEvent);
        if (authError is not null)
        {
            return authError;
        }

        if (existingEvent.Status is EventStatus.Cancelled or EventStatus.Completed)
        {
            return ServiceResult<EventDetailsDto>.Conflict(
                string.Format(EventConstants.Errors.CannotRemoveImageWithStatusFormat, existingEvent.Status));
        }

        string? previousImageUrl = existingEvent.ImageUrl;
        string? previousImagePublicId = existingEvent.ImagePublicId;
        if (!string.IsNullOrWhiteSpace(previousImageUrl) || !string.IsNullOrWhiteSpace(previousImagePublicId))
        {
            existingEvent.ImageUrl = null;
            existingEvent.ImagePublicId = null;
            _eventRepository.Update(existingEvent);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(previousImagePublicId))
            {
                await _eventImageStorage.DeleteAsync(previousImagePublicId, cancellationToken);
            }
        }

        return await GetByIdAsync(id, cancellationToken);
    }

    private static List<string> ValidateUpdateStatusRequest(UpdateEventStatusRequest request)
    {
        var errors = new List<string>();
        if (!Enum.IsDefined(request.Status))
        {
            errors.Add(EventConstants.Errors.InvalidStatus);
        }

        return errors;
    }

    private static async Task<List<string>> ValidateImageUploadAsync(
        EventImageUpload upload,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();

        if (upload.Length <= 0)
        {
            errors.Add(EventConstants.Errors.ImageRequired);
            return errors;
        }

        if (upload.Length > EventConstants.MaxImageSizeBytes)
        {
            errors.Add(EventConstants.Errors.ImageTooLarge);
            return errors;
        }

        var extension = Path.GetExtension(upload.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedImageExtensions.Contains(extension))
        {
            errors.Add(EventConstants.Errors.InvalidImageExtension);
            return errors;
        }

        if (string.IsNullOrWhiteSpace(upload.ContentType) || !AllowedImageContentTypes.Contains(upload.ContentType))
        {
            errors.Add(EventConstants.Errors.InvalidImageContentType);
            return errors;
        }

        var header = new byte[12];
        var bytesRead = await upload.Content.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        if (upload.Content.CanSeek)
        {
            upload.Content.Position = 0;
        }

        if (!HasValidImageSignature(header, bytesRead, extension))
        {
            errors.Add(EventConstants.Errors.InvalidImageSignature);
        }

        return errors;
    }

    private static bool HasValidImageSignature(byte[] header, int bytesRead, string extension)
    {
        var ext = extension.ToLowerInvariant();
        return ext switch
        {
            EventConstants.JpgExtension or EventConstants.JpegExtension => bytesRead >= 3 &&
                header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            EventConstants.PngExtension => bytesRead >= 8 &&
                header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
            EventConstants.WebpExtension => bytesRead >= 12 &&
                header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
            _ => false
        };
    }

    private EventVisibilityContext GetReadVisibilityContext()
    {
        var currentUserId = _currentUserService.UserId;

        if (_currentUserService.IsInRole(RoleConstants.Admin))
        {
            return new EventVisibilityContext(null, IncludeAllStatuses: true, CurrentUserId: currentUserId);
        }

        if (_currentUserService.IsInRole(RoleConstants.Organizer) && currentUserId is Guid organizerId)
        {
            return new EventVisibilityContext(organizerId, IncludeAllStatuses: false, CurrentUserId: currentUserId);
        }

        return new EventVisibilityContext(null, IncludeAllStatuses: false, CurrentUserId: currentUserId);
    }

    private ServiceResult? AuthorizeEventManagement(Event existingEvent)
    {
        if (_currentUserService.UserId is not Guid currentUserId)
        {
            return ServiceResult.Unauthorized(ValidationConstants.AuthenticationRequired);
        }

        if (_currentUserService.IsInRole(RoleConstants.Admin))
        {
            return null;
        }

        if (_currentUserService.IsInRole(RoleConstants.Organizer) &&
            existingEvent.OrganizerId == currentUserId)
        {
            return null;
        }

        return ServiceResult.Forbidden(EventConstants.Errors.ManageForbidden);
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

    private async Task<List<string>> ValidateEventRequestAsync(
        EventWriteRequest request,
        Event? existingEvent,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            errors.Add(EventConstants.Errors.TitleRequired);
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            errors.Add(EventConstants.Errors.DescriptionRequired);
        }

        if (!request.IsOnline && string.IsNullOrWhiteSpace(request.VenueName))
        {
            errors.Add(EventConstants.Errors.VenueNameRequired);
        }

        if (request.IsOnline && string.IsNullOrWhiteSpace(request.OnlineUrl))
        {
            errors.Add(EventConstants.Errors.OnlineUrlRequired);
        }

        if (request.EndAtUtc <= request.StartAtUtc)
        {
            errors.Add(EventConstants.Errors.EndAfterStart);
        }

        if (existingEvent is null && request.StartAtUtc <= utcNow)
        {
            errors.Add(EventConstants.Errors.StartInFuture);
        }

        if (request.RegistrationStartAtUtc.HasValue != request.RegistrationEndAtUtc.HasValue)
        {
            errors.Add(EventConstants.Errors.RegistrationWindowPairRequired);
        }
        else if (request.RegistrationStartAtUtc.HasValue && request.RegistrationEndAtUtc.HasValue)
        {
            if (request.RegistrationEndAtUtc.Value <= request.RegistrationStartAtUtc.Value)
            {
                errors.Add(EventConstants.Errors.RegistrationEndAfterStart);
            }

            if (request.RegistrationEndAtUtc.Value > request.StartAtUtc)
            {
                errors.Add(EventConstants.Errors.RegistrationEndBeforeEventStart);
            }
        }

        if (request.Capacity <= 0)
        {
            errors.Add(EventConstants.Errors.CapacityPositive);
        }
        else if (existingEvent is not null)
        {
            var activeRegistrations = await _eventRepository.GetActiveRegistrationCountAsync(
                existingEvent.Id,
                cancellationToken);

            if (request.Capacity < activeRegistrations)
            {
                errors.Add(string.Format(EventConstants.Errors.CapacityBelowActiveRegistrationsFormat, activeRegistrations));
            }
        }

        if (request.TicketPrice < 0)
        {
            errors.Add(EventConstants.Errors.TicketPriceNonNegative);
        }

        var currency = NormalizeCurrency(request.Currency);
        if (currency.Length != EventConstants.IsoCurrencyCodeLength)
        {
            errors.Add(EventConstants.Errors.InvalidCurrencyCode);
        }

        if (request.Status == EventStatus.Cancelled)
        {
            errors.Add(EventConstants.Errors.UseCancelEndpoint);
        }
        else if (existingEvent is null && request.Status == EventStatus.Completed)
        {
            errors.Add(EventConstants.Errors.CannotCreateCompleted);
        }

        var category = await _categoryRepository.GetByIdAsync(request.CategoryId, cancellationToken);
        if (category is null || !category.IsActive)
        {
            errors.Add(EventConstants.Errors.CategoryInvalidOrInactive);
        }

        return errors;
    }

    private async Task<string> GenerateUniqueSlugAsync(
        string title,
        Guid? excludeEventId,
        CancellationToken cancellationToken)
    {
        var baseSlug = SlugGenerator.ToSlug(title);
        if (string.IsNullOrWhiteSpace(baseSlug))
        {
            baseSlug = EventConstants.FallbackSlug;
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

    private static void NormalizeEventInput(EventInput input)
    {
        input.Title = input.Title.Trim();
        input.Description = input.Description.Trim();
        input.VenueName = NormalizeVenueName(input.VenueName, input.IsOnline);
        input.Address = TrimOrNull(input.Address);
        input.City = TrimOrNull(input.City);
        input.OnlineUrl = TrimOrNull(input.OnlineUrl);
        input.Currency = NormalizeCurrency(input.Currency);
    }

    private static string NormalizeVenueName(string venueName, bool isOnline)
        => string.IsNullOrWhiteSpace(venueName) && isOnline ? EventConstants.DefaultOnlineVenueName : venueName.Trim();

    private static string NormalizeCurrency(string? currency)
        => string.IsNullOrWhiteSpace(currency) ? EventConstants.DefaultCurrency : currency.Trim().ToUpperInvariant();

    private static string? TrimOrNull(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
