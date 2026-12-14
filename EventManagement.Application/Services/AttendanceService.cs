using AutoMapper;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Attendance;
using EventManagement.Application.DTOs.Common;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public sealed class AttendanceService : IAttendanceService
{
    private readonly IAttendanceRepository _attendanceRepository;
    private readonly IRegistrationRepository _registrationRepository;
    private readonly IEventRepository _eventRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly IMapper _mapper;

    public AttendanceService(
        IAttendanceRepository attendanceRepository,
        IRegistrationRepository registrationRepository,
        IEventRepository eventRepository,
        ICurrentUserService currentUserService,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        IMapper mapper)
    {
        _attendanceRepository = attendanceRepository;
        _registrationRepository = registrationRepository;
        _eventRepository = eventRepository;
        _currentUserService = currentUserService;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _mapper = mapper;
    }

    public async Task<ServiceResult<AttendanceDto>> CheckInAsync(
        CheckInAttendanceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid currentUserId)
        {
            return ServiceResult<AttendanceDto>.Unauthorized("Authentication is required to check in attendees.");
        }

        if (request.EventId == Guid.Empty)
        {
            return ServiceResult<AttendanceDto>.BadRequest("EventId is required.");
        }

        var hasRegistrationId = request.RegistrationId.HasValue && request.RegistrationId.Value != Guid.Empty;
        var normalizedTicketCode = string.IsNullOrWhiteSpace(request.TicketCode)
            ? null
            : request.TicketCode.Trim();

        if (!hasRegistrationId && normalizedTicketCode is null)
        {
            return ServiceResult<AttendanceDto>.BadRequest("Either RegistrationId or TicketCode is required.");
        }

        var existingEvent = await _eventRepository.GetByIdAsync(request.EventId, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult<AttendanceDto>.NotFound($"Event '{request.EventId}' was not found.");
        }

        if (!CanManageEvent(existingEvent, currentUserId))
        {
            return ServiceResult<AttendanceDto>.Forbidden("You do not have permission to check in attendees for this event.");
        }

        if (existingEvent.Status == EventStatus.Cancelled)
        {
            return ServiceResult<AttendanceDto>.Conflict("Cannot check in attendees for a cancelled event.");
        }

        var registration = hasRegistrationId
            ? await _registrationRepository.GetByIdWithEventAsync(request.RegistrationId!.Value, cancellationToken)
            : await _registrationRepository.GetByTicketCodeWithEventAsync(normalizedTicketCode!, cancellationToken);

        if (registration is null)
        {
            return ServiceResult<AttendanceDto>.NotFound("Registration was not found.");
        }

        if (registration.EventId != request.EventId)
        {
            return ServiceResult<AttendanceDto>.BadRequest("The registration does not belong to the specified event.");
        }

        if (registration.Status == RegistrationStatus.Cancelled)
        {
            return ServiceResult<AttendanceDto>.Conflict("Cannot check in a cancelled registration.");
        }

        if (registration.Status != RegistrationStatus.Confirmed)
        {
            return ServiceResult<AttendanceDto>.Conflict(
                $"Only confirmed registrations can be checked in (current status: {registration.Status}).");
        }

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _registrationRepository.AcquireRegistrationLockAsync(registration.Id, ct);

            if (await _attendanceRepository.ExistsByRegistrationIdAsync(registration.Id, ct))
            {
                return ServiceResult<AttendanceDto>.Conflict("This registration has already been checked in.");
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
            return ServiceResult<AttendanceDto>.Unauthorized("Authentication is required to check out attendees.");
        }

        if (request.EventId == Guid.Empty)
        {
            return ServiceResult<AttendanceDto>.BadRequest("EventId is required.");
        }

        var hasRegistrationId = request.RegistrationId.HasValue && request.RegistrationId.Value != Guid.Empty;
        var normalizedTicketCode = string.IsNullOrWhiteSpace(request.TicketCode)
            ? null
            : request.TicketCode.Trim();

        if (!hasRegistrationId && normalizedTicketCode is null)
        {
            return ServiceResult<AttendanceDto>.BadRequest("Either RegistrationId or TicketCode is required.");
        }

        var existingEvent = await _eventRepository.GetByIdAsync(request.EventId, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult<AttendanceDto>.NotFound($"Event '{request.EventId}' was not found.");
        }

        if (!CanManageEvent(existingEvent, currentUserId))
        {
            return ServiceResult<AttendanceDto>.Forbidden("You do not have permission to check out attendees for this event.");
        }

        if (existingEvent.Status == EventStatus.Cancelled)
        {
            return ServiceResult<AttendanceDto>.Conflict("Cannot check out attendees for a cancelled event.");
        }

        var registration = hasRegistrationId
            ? await _registrationRepository.GetByIdWithEventAsync(request.RegistrationId!.Value, cancellationToken)
            : await _registrationRepository.GetByTicketCodeWithEventAsync(normalizedTicketCode!, cancellationToken);

        if (registration is null)
        {
            return ServiceResult<AttendanceDto>.NotFound("Registration was not found.");
        }

        if (registration.EventId != request.EventId)
        {
            return ServiceResult<AttendanceDto>.BadRequest("The registration does not belong to the specified event.");
        }

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _registrationRepository.AcquireRegistrationLockAsync(registration.Id, ct);

            var attendance = await _attendanceRepository.GetByRegistrationIdAsync(registration.Id, ct);
            if (attendance is null)
            {
                return ServiceResult<AttendanceDto>.Conflict("Attendee must be checked in before checking out.");
            }

            if (attendance.Status == AttendanceStatus.CheckedOut)
            {
                return ServiceResult<AttendanceDto>.Conflict("This registration has already been checked out.");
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
            return ServiceResult<PagedResultDto<AttendanceDto>>.Unauthorized("Authentication is required to view attendance.");
        }

        var existingEvent = await _eventRepository.GetByIdAsync(eventId, cancellationToken);
        if (existingEvent is null)
        {
            return ServiceResult<PagedResultDto<AttendanceDto>>.NotFound($"Event '{eventId}' was not found.");
        }

        if (!CanManageEvent(existingEvent, currentUserId))
        {
            return ServiceResult<PagedResultDto<AttendanceDto>>.Forbidden(
                "You do not have permission to view attendance for this event.");
        }

        var normalized = new AttendanceQueryParameters
        {
            Search = query.GetNormalizedSearch(),
            Status = query.Status,
            SortBy = query.GetNormalizedSortBy("CheckedInAtUtc asc"),
            IsDescending = query.IsDescending,
            Skip = query.GetNormalizedSkip(),
            Take = query.GetNormalizedTake()
        };

        var result = await _attendanceRepository.GetByEventAsync(eventId, normalized, cancellationToken);
        return ServiceResult<PagedResultDto<AttendanceDto>>.Ok(_mapper.Map<PagedResultDto<AttendanceDto>>(result));
    }

    private bool CanManageEvent(Event existingEvent, Guid currentUserId)
        => _currentUserService.IsInRole(nameof(UserRole.Admin)) ||
           (_currentUserService.IsInRole(nameof(UserRole.Organizer)) && existingEvent.OrganizerId == currentUserId);
}
