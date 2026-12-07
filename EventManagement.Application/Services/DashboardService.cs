using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Dashboard;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly IDashboardRepository _dashboardRepository;
    private readonly ICurrentUserService _currentUserService;

    public DashboardService(
        IDashboardRepository dashboardRepository,
        ICurrentUserService currentUserService)
    {
        _dashboardRepository = dashboardRepository;
        _currentUserService = currentUserService;
    }

    public async Task<ServiceResult<AdminDashboardDto>> GetAdminDashboardAsync(
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is null)
        {
            return ServiceResult<AdminDashboardDto>.Unauthorized("Authentication is required.");
        }

        if (!_currentUserService.IsInRole(nameof(UserRole.Admin)))
        {
            return ServiceResult<AdminDashboardDto>.Forbidden("Admin access is required to view this dashboard.");
        }

        var dashboard = await _dashboardRepository.GetAdminDashboardAsync(cancellationToken);
        return ServiceResult<AdminDashboardDto>.Ok(dashboard);
    }

    public async Task<ServiceResult<OrganizerDashboardDto>> GetOrganizerDashboardAsync(
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid organizerId)
        {
            return ServiceResult<OrganizerDashboardDto>.Unauthorized("Authentication is required.");
        }

        var isEventManager = _currentUserService.IsInRole(nameof(UserRole.Organizer)) ||
                             _currentUserService.IsInRole(nameof(UserRole.Admin));

        if (!isEventManager)
        {
            return ServiceResult<OrganizerDashboardDto>.Forbidden(
                "Organizer or Admin access is required to view this dashboard.");
        }

        var dashboard = await _dashboardRepository.GetOrganizerDashboardAsync(organizerId, cancellationToken);
        return ServiceResult<OrganizerDashboardDto>.Ok(dashboard);
    }
}
