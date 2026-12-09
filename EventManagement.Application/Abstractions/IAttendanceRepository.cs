using EventManagement.Application.DTOs.Attendance;
using EventManagement.Application.DTOs.Common;
using EventManagement.Domain.Entities;

namespace EventManagement.Application.Abstractions;

public interface IAttendanceRepository : IRepository<Attendance>
{
    Task<bool> ExistsByRegistrationIdAsync(Guid registrationId, CancellationToken cancellationToken = default);
    Task<Attendance?> GetByRegistrationIdAsync(Guid registrationId, CancellationToken cancellationToken = default);
    Task<AttendanceDto?> GetDetailsByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResultDto<AttendanceDto>> GetByEventAsync(
        Guid eventId,
        AttendanceQueryParameters query,
        CancellationToken cancellationToken = default);
}
