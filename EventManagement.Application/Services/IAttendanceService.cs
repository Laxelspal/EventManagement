using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Attendance;
using EventManagement.Application.DTOs.Common;

namespace EventManagement.Application.Services;

public interface IAttendanceService
{
    Task<ServiceResult<AttendanceDto>> CheckInAsync(
        CheckInAttendanceRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AttendanceDto>> CheckOutAsync(
        CheckOutAttendanceRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResultDto<AttendanceDto>>> GetEventAttendanceAsync(
        Guid eventId,
        AttendanceQueryParameters query,
        CancellationToken cancellationToken = default);
}
