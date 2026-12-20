using AutoMapper;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Registrations;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using System.Security.Cryptography;

namespace EventManagement.Application.Services;

public sealed class RegistrationService : IRegistrationService
{
    private readonly IRegistrationRepository _registrationRepository;
    private readonly IEventRepository _eventRepository;
    private readonly IPaymentService _paymentService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly IMapper _mapper;

    public RegistrationService(
        IRegistrationRepository registrationRepository,
        IEventRepository eventRepository,
        IPaymentService paymentService,
        ICurrentUserService currentUserService,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        IMapper mapper)
    {
        _registrationRepository = registrationRepository;
        _eventRepository = eventRepository;
        _paymentService = paymentService;
        _currentUserService = currentUserService;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _mapper = mapper;
    }

    public async Task<ServiceResult<RegistrationDto>> CreateAsync(
        CreateRegistrationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid userId)
        {
            return ServiceResult<RegistrationDto>.Unauthorized(RegistrationConstants.Errors.RegisterAuthRequired);
        }

        var validationErrors = ValidateCreateRegistrationRequest(request);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<RegistrationDto>.BadRequest(string.Join(" ", validationErrors));
        }

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _registrationRepository.AcquireEventLockAsync(request.EventId, ct);

            var existingEvent = await _eventRepository.GetByIdAsync(request.EventId, ct);
            if (existingEvent is null)
            {
                return ServiceResult<RegistrationDto>.NotFound(
                    string.Format(EventConstants.Errors.NotFoundFormat, request.EventId));
            }

            if (existingEvent.Status == EventStatus.Cancelled)
            {
                return ServiceResult<RegistrationDto>.Conflict(RegistrationConstants.Errors.CancelledEvent);
            }

            if (existingEvent.Status != EventStatus.Published)
            {
                return ServiceResult<RegistrationDto>.Conflict(RegistrationConstants.Errors.EventNotPublished);
            }

            var utcNow = _timeProvider.GetUtcNow().UtcDateTime;

            if (existingEvent.RegistrationStartAtUtc.HasValue && utcNow < existingEvent.RegistrationStartAtUtc.Value)
            {
                return ServiceResult<RegistrationDto>.Conflict(RegistrationConstants.Errors.WindowNotStarted);
            }

            if (existingEvent.RegistrationEndAtUtc.HasValue && utcNow > existingEvent.RegistrationEndAtUtc.Value)
            {
                return ServiceResult<RegistrationDto>.Conflict(RegistrationConstants.Errors.WindowClosed);
            }

            if (utcNow >= existingEvent.StartAtUtc)
            {
                return ServiceResult<RegistrationDto>.Conflict(RegistrationConstants.Errors.EventAlreadyStarted);
            }

            if (await _registrationRepository.HasActiveRegistrationAsync(request.EventId, userId, ct))
            {
                return ServiceResult<RegistrationDto>.Conflict(RegistrationConstants.Errors.DuplicateActiveRegistration);
            }

            var activeRegistrations = await _eventRepository.GetActiveRegistrationCountAsync(request.EventId, ct);
            if (activeRegistrations >= existingEvent.Capacity)
            {
                return ServiceResult<RegistrationDto>.Conflict(RegistrationConstants.Errors.CapacityReached);
            }

            var ticketCode = await GenerateUniqueTicketCodeAsync(utcNow, ct);

            var registration = new Registration
            {
                EventId = existingEvent.Id,
                UserId = userId,
                TicketCode = ticketCode,
                UnitPrice = existingEvent.TicketPrice,
                Status = existingEvent.TicketPrice == 0m
                    ? RegistrationStatus.Confirmed
                    : RegistrationStatus.Pending,
                RegisteredAtUtc = utcNow
            };

            await _registrationRepository.AddAsync(registration, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            var details = await _registrationRepository.GetDetailsByIdAsync(registration.Id, ct);
            return ServiceResult<RegistrationDto>.Created(_mapper.Map<RegistrationDto>(details!));
        }, cancellationToken);
    }

    public async Task<ServiceResult<PagedResultDto<RegistrationDto>>> GetMyRegistrationsAsync(
        RegistrationQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid userId)
        {
            return ServiceResult<PagedResultDto<RegistrationDto>>.Unauthorized(ValidationConstants.AuthenticationRequired);
        }

        var normalized = NormalizeQuery(query);
        var paged = await _registrationRepository.SearchAsync(
            normalized,
            new RegistrationScope(UserId: userId),
            cancellationToken);

        return ServiceResult<PagedResultDto<RegistrationDto>>.Ok(_mapper.Map<PagedResultDto<RegistrationDto>>(paged));
    }

    public async Task<ServiceResult<PagedResultDto<RegistrationDto>>> GetEventRegistrationsAsync(
        Guid eventId,
        RegistrationQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid currentUserId)
        {
            return ServiceResult<PagedResultDto<RegistrationDto>>.Unauthorized(ValidationConstants.AuthenticationRequired);
        }

        var existingEvent = await _eventRepository.GetByIdAsync(eventId, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult<PagedResultDto<RegistrationDto>>.NotFound(
                string.Format(EventConstants.Errors.NotFoundFormat, eventId));
        }

        var isAdmin = _currentUserService.IsInRole(RoleConstants.Admin);
        var isOwningOrganizer = _currentUserService.IsInRole(RoleConstants.Organizer) &&
                                existingEvent.OrganizerId == currentUserId;

        if (!isAdmin && !isOwningOrganizer)
        {
            return ServiceResult<PagedResultDto<RegistrationDto>>.Forbidden(
                RegistrationConstants.Errors.ViewEventRegistrationsForbidden);
        }

        var normalized = NormalizeQuery(query);
        var paged = await _registrationRepository.SearchAsync(
            normalized,
            new RegistrationScope(EventId: eventId),
            cancellationToken);

        return ServiceResult<PagedResultDto<RegistrationDto>>.Ok(_mapper.Map<PagedResultDto<RegistrationDto>>(paged));
    }

    public async Task<ServiceResult<RegistrationDto>> CancelAsync(
        Guid id,
        CancelRegistrationRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid currentUserId)
        {
            return ServiceResult<RegistrationDto>.Unauthorized(ValidationConstants.AuthenticationRequired);
        }

        var isAdmin = _currentUserService.IsInRole(RoleConstants.Admin);

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _registrationRepository.AcquireRegistrationLockAsync(id, ct);

            var registration = await _registrationRepository.GetByIdAsync(id, ct);
            if (registration is null)
            {
                return ServiceResult<RegistrationDto>.NotFound(
                    string.Format(RegistrationConstants.Errors.NotFoundByIdFormat, id));
            }

            if (registration.UserId != currentUserId && !isAdmin)
            {
                return ServiceResult<RegistrationDto>.Forbidden(RegistrationConstants.Errors.CancelForbidden);
            }

            if (registration.Status == RegistrationStatus.Cancelled)
            {
                return ServiceResult<RegistrationDto>.Conflict(RegistrationConstants.Errors.AlreadyCancelled);
            }

            var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
            registration.Status = RegistrationStatus.Cancelled;
            registration.CancelledAtUtc = utcNow;
            registration.CancellationReason = string.IsNullOrWhiteSpace(request?.Reason)
                ? null
                : request.Reason.Trim();

            _registrationRepository.Update(registration);
            await _paymentService.RefundRegistrationPaymentsAsync(registration, utcNow, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            var details = await _registrationRepository.GetDetailsByIdAsync(id, ct);
            return ServiceResult<RegistrationDto>.Ok(_mapper.Map<RegistrationDto>(details!));
        }, cancellationToken);
    }

    private static List<string> ValidateCreateRegistrationRequest(CreateRegistrationRequest request)
    {
        var errors = new List<string>();
        if (request.EventId == Guid.Empty)
        {
            errors.Add(ValidationConstants.EventIdRequired);
        }

        return errors;
    }

    private async Task<string> GenerateUniqueTicketCodeAsync(DateTime utcNow, CancellationToken cancellationToken)
    {
        var datePart = utcNow.ToString(RegistrationConstants.TicketDateFormat);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var code = $"{RegistrationConstants.TicketPrefix}-{datePart}-{RandomNumberGenerator.GetString(RegistrationConstants.TicketAlphabet, 8)}";
            if (!await _registrationRepository.ExistsByTicketCodeAsync(code, cancellationToken))
            {
                return code;
            }
        }

        return $"{RegistrationConstants.TicketPrefix}-{datePart}-{Guid.NewGuid():N}"[..25].ToUpperInvariant();
    }

    private static RegistrationQueryParameters NormalizeQuery(RegistrationQueryParameters query)
    {
        return new RegistrationQueryParameters
        {
            Search = query.GetNormalizedSearch(),
            Status = query.Status,
            EventId = query.EventId,
            FromDateUtc = query.FromDateUtc,
            ToDateUtc = query.ToDateUtc,
            SortBy = query.GetNormalizedSortBy(RegistrationConstants.DefaultSortBy),
            IsDescending = query.IsDescending,
            Skip = query.GetNormalizedSkip(),
            Take = query.GetNormalizedTake()
        };
    }
}
