using AutoMapper;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Attendance;
using EventManagement.Application.DTOs.Common;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public sealed class AttendanceService(
    IAttendanceRepository attendanceRepository,
    IRegistrationRepository registrationRepository,
    IEventRepository eventRepository,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IMapper mapper) : IAttendanceService
{
    private readonly IAttendanceRepository _attendanceRepository = attendanceRepository;
    private readonly IRegistrationRepository _registrationRepository = registrationRepository;
    private readonly IEventRepository _eventRepository = eventRepository;
    private readonly ICurrentUserService _currentUserService = currentUserService;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly IMapper _mapper = mapper;

    public async Task<ServiceResult<AttendanceDto>> CheckInAsync(
        CheckInAttendanceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid currentUserId)
        {
            return ServiceResult<AttendanceDto>.Unauthorized(AttendanceConstants.Errors.CheckInAuthRequired);
        }

        var validationErrors = ValidateCheckInRequest(request);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<AttendanceDto>.BadRequest(string.Join(" ", validationErrors));
        }

        var hasRegistrationId = request.RegistrationId.HasValue && request.RegistrationId.Value != Guid.Empty;
        var normalizedTicketCode = string.IsNullOrWhiteSpace(request.TicketCode)
            ? null
            : request.TicketCode.Trim();

        var existingEvent = await _eventRepository.GetByIdAsync(request.EventId, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult<AttendanceDto>.NotFound(string.Format(EventConstants.Errors.NotFoundFormat, request.EventId));
        }

        if (!CanManageEvent(existingEvent, currentUserId))
        {
            return ServiceResult<AttendanceDto>.Forbidden(AttendanceConstants.Errors.CheckInForbidden);
        }

        if (existingEvent.Status == EventStatus.Cancelled)
        {
            return ServiceResult<AttendanceDto>.Conflict(AttendanceConstants.Errors.CheckInCancelledEvent);
        }

        var registration = hasRegistrationId
            ? await _registrationRepository.GetByIdWithEventAsync(request.RegistrationId!.Value, cancellationToken)
            : await _registrationRepository.GetByTicketCodeWithEventAsync(normalizedTicketCode!, cancellationToken);

        if (registration is null)
        {
            return ServiceResult<AttendanceDto>.NotFound(RegistrationConstants.Errors.NotFound);
        }

        if (registration.EventId != request.EventId)
        {
            return ServiceResult<AttendanceDto>.BadRequest(AttendanceConstants.Errors.RegistrationEventMismatch);
        }

        if (registration.Status == RegistrationStatus.Cancelled)
        {
            return ServiceResult<AttendanceDto>.Conflict(AttendanceConstants.Errors.CheckInCancelledRegistration);
        }

        if (registration.Status != RegistrationStatus.Confirmed)
        {
            return ServiceResult<AttendanceDto>.Conflict(
                string.Format(AttendanceConstants.Errors.OnlyConfirmedCanCheckInFormat, registration.Status));
        }

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _registrationRepository.AcquireRegistrationLockAsync(registration.Id, ct);

            if (await _attendanceRepository.ExistsByRegistrationIdAsync(registration.Id, ct))
            {
                return ServiceResult<AttendanceDto>.Conflict(AttendanceConstants.Errors.AlreadyCheckedIn);
            }

            var attendance = new Attendance
            {
                RegistrationId = registration.Id,
                CheckedInByUserId = currentUserId,
                Status = AttendanceStatus.CheckedIn,
                CheckedInAtUtc = _timeProvider.GetUtcNow().UtcDateTime,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim()
            };

            await _attendanceRepository.AddAsync(attendance, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            var details = await _attendanceRepository.GetDetailsByIdAsync(attendance.Id, ct);
            return ServiceResult<AttendanceDto>.Created(_mapper.Map<AttendanceDto>(details!));
        }, cancellationToken);
    }

    public async Task<ServiceResult<AttendanceDto>> CheckOutAsync(
        CheckOutAttendanceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid currentUserId)
        {
            return ServiceResult<AttendanceDto>.Unauthorized(AttendanceConstants.Errors.CheckOutAuthRequired);
        }

        var validationErrors = ValidateCheckOutRequest(request);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<AttendanceDto>.BadRequest(string.Join(" ", validationErrors));
        }

        var hasRegistrationId = request.RegistrationId.HasValue && request.RegistrationId.Value != Guid.Empty;
        var normalizedTicketCode = string.IsNullOrWhiteSpace(request.TicketCode)
            ? null
            : request.TicketCode.Trim();

        var existingEvent = await _eventRepository.GetByIdAsync(request.EventId, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult<AttendanceDto>.NotFound(string.Format(EventConstants.Errors.NotFoundFormat, request.EventId));
        }

        if (!CanManageEvent(existingEvent, currentUserId))
        {
            return ServiceResult<AttendanceDto>.Forbidden(AttendanceConstants.Errors.CheckOutForbidden);
        }

        if (existingEvent.Status == EventStatus.Cancelled)
        {
            return ServiceResult<AttendanceDto>.Conflict(AttendanceConstants.Errors.CheckOutCancelledEvent);
        }

        var registration = hasRegistrationId
            ? await _registrationRepository.GetByIdWithEventAsync(request.RegistrationId!.Value, cancellationToken)
            : await _registrationRepository.GetByTicketCodeWithEventAsync(normalizedTicketCode!, cancellationToken);

        if (registration is null)
        {
            return ServiceResult<AttendanceDto>.NotFound(RegistrationConstants.Errors.NotFound);
        }

        if (registration.EventId != request.EventId)
        {
            return ServiceResult<AttendanceDto>.BadRequest(AttendanceConstants.Errors.RegistrationEventMismatch);
        }

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _registrationRepository.AcquireRegistrationLockAsync(registration.Id, ct);

            var attendance = await _attendanceRepository.GetByRegistrationIdAsync(registration.Id, ct);
            if (attendance is null)
            {
                return ServiceResult<AttendanceDto>.Conflict(AttendanceConstants.Errors.MustCheckInBeforeCheckOut);
            }

            if (attendance.Status == AttendanceStatus.CheckedOut)
            {
                return ServiceResult<AttendanceDto>.Conflict(AttendanceConstants.Errors.AlreadyCheckedOut);
            }

            attendance.Status = AttendanceStatus.CheckedOut;
            attendance.CheckedOutAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
            if (!string.IsNullOrWhiteSpace(request.Notes))
            {
                attendance.Notes = request.Notes.Trim();
            }

            _attendanceRepository.Update(attendance);
            await _unitOfWork.SaveChangesAsync(ct);

            var details = await _attendanceRepository.GetDetailsByIdAsync(attendance.Id, ct);
            return ServiceResult<AttendanceDto>.Ok(_mapper.Map<AttendanceDto>(details!));
        }, cancellationToken);
    }

    public async Task<ServiceResult<PagedResultDto<AttendanceDto>>> GetEventAttendanceAsync(
        Guid eventId,
        AttendanceQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid currentUserId)
        {
            return ServiceResult<PagedResultDto<AttendanceDto>>.Unauthorized(AttendanceConstants.Errors.ViewAuthRequired);
        }

        var existingEvent = await _eventRepository.GetByIdAsync(eventId, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult<PagedResultDto<AttendanceDto>>.NotFound(string.Format(EventConstants.Errors.NotFoundFormat, eventId));
        }

        if (!CanManageEvent(existingEvent, currentUserId))
        {
            return ServiceResult<PagedResultDto<AttendanceDto>>.Forbidden(AttendanceConstants.Errors.ViewForbidden);
        }

        var normalized = new AttendanceQueryParameters
        {
            Search = query.GetNormalizedSearch(),
            Status = query.Status,
            SortBy = query.GetNormalizedSortBy(AttendanceConstants.DefaultSortBy),
            IsDescending = query.IsDescending,
            Skip = query.GetNormalizedSkip(),
            Take = query.GetNormalizedTake()
        };

        var result = await _attendanceRepository.GetByEventAsync(eventId, normalized, cancellationToken);
        return ServiceResult<PagedResultDto<AttendanceDto>>.Ok(_mapper.Map<PagedResultDto<AttendanceDto>>(result));
    }

    private static List<string> ValidateCheckInRequest(CheckInAttendanceRequest request)
        => ValidateAttendanceRequest(request.EventId, request.RegistrationId, request.TicketCode);

    private static List<string> ValidateCheckOutRequest(CheckOutAttendanceRequest request)
        => ValidateAttendanceRequest(request.EventId, request.RegistrationId, request.TicketCode);

    private static List<string> ValidateAttendanceRequest(Guid eventId, Guid? registrationId, string? ticketCode)
    {
        var errors = new List<string>();

        if (eventId == Guid.Empty)
        {
            errors.Add(ValidationConstants.EventIdRequired);
        }

        var hasRegistrationId = registrationId.HasValue && registrationId.Value != Guid.Empty;
        var hasTicketCode = !string.IsNullOrWhiteSpace(ticketCode);

        if (!hasRegistrationId && !hasTicketCode)
        {
            errors.Add(ValidationConstants.RegistrationOrTicketRequired);
        }

        return errors;
    }

    private bool CanManageEvent(Event existingEvent, Guid currentUserId)
        => _currentUserService.IsInRole(RoleConstants.Admin) ||
           (_currentUserService.IsInRole(RoleConstants.Organizer) && existingEvent.OrganizerId == currentUserId);
}
