using EventManagement.Application.DTOs.Common;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Attendance;

public sealed class AttendanceQueryParameters : PaginationDto
{
    public AttendanceStatus? Status { get; set; }
}
