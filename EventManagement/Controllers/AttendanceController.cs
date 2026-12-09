using EventManagement.Application.DTOs.Attendance;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.Services;
using EventManagement.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthorizationPolicies.RequireEventManager)]
public sealed class AttendanceController : ApiControllerBase
{
    private readonly IAttendanceService _attendanceService;

    public AttendanceController(IAttendanceService attendanceService)
    {
        _attendanceService = attendanceService;
    }

    [HttpPost("check-in")]
    public async Task<ActionResult<ApiResponse<AttendanceDto>>> CheckIn(
        [FromBody] CheckInAttendanceRequest request,
        CancellationToken cancellationToken = default)
        => FromResult(await _attendanceService.CheckInAsync(request, cancellationToken));

    [HttpPost("check-out")]
    public async Task<ActionResult<ApiResponse<AttendanceDto>>> CheckOut(
        [FromBody] CheckOutAttendanceRequest request,
        CancellationToken cancellationToken = default)
        => FromResult(await _attendanceService.CheckOutAsync(request, cancellationToken));

    [HttpGet("/api/events/{id:guid}/attendance")]
    public async Task<ActionResult<ApiResponse<PagedResultDto<AttendanceDto>>>> GetEventAttendance(
        Guid id,
        [FromQuery] AttendanceQueryParameters query,
        CancellationToken cancellationToken = default)
        => FromResult(await _attendanceService.GetEventAttendanceAsync(id, query, cancellationToken));
}
