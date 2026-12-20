using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Dashboard;
using EventManagement.Domain.Constants;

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
            return ServiceResult<AdminDashboardDto>.Unauthorized(ValidationConstants.AuthenticationRequired);
        }

        if (!_currentUserService.IsInRole(RoleConstants.Admin))
        {
            return ServiceResult<AdminDashboardDto>.Forbidden(UserConstants.Errors.AdminDashboardForbidden);
        }

        var dashboard = await _dashboardRepository.GetAdminDashboardAsync(cancellationToken);
        return ServiceResult<AdminDashboardDto>.Ok(dashboard);
    }

    public async Task<ServiceResult<OrganizerDashboardDto>> GetOrganizerDashboardAsync(
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid organizerId)
        {
            return ServiceResult<OrganizerDashboardDto>.Unauthorized(ValidationConstants.AuthenticationRequired);
        }

        var isEventManager = _currentUserService.IsInRole(RoleConstants.Organizer) ||
                             _currentUserService.IsInRole(RoleConstants.Admin);

        if (!isEventManager)
        {
            return ServiceResult<OrganizerDashboardDto>.Forbidden(UserConstants.Errors.OrganizerDashboardForbidden);
        }

        var dashboard = await _dashboardRepository.GetOrganizerDashboardAsync(organizerId, cancellationToken);
        return ServiceResult<OrganizerDashboardDto>.Ok(dashboard);
    }
}
