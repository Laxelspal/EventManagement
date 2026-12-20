using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Dashboard;
using EventManagement.Application.Services;
using EventManagement.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class DashboardController(IDashboardService dashboardService) : ApiControllerBase
{

    [HttpGet("admin")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdmin)]
    public async Task<ActionResult<ApiResponse<AdminDashboardDto>>> GetAdminDashboard(
        CancellationToken cancellationToken = default)
        => FromResult(await dashboardService.GetAdminDashboardAsync(cancellationToken));

    [HttpGet("organizer")]
    [Authorize(Policy = AuthorizationPolicies.RequireEventManager)]
    public async Task<ActionResult<ApiResponse<OrganizerDashboardDto>>> GetOrganizerDashboard(
        CancellationToken cancellationToken = default)
        => FromResult(await dashboardService.GetOrganizerDashboardAsync(cancellationToken));
}
