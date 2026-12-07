using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Dashboard;

namespace EventManagement.Application.Services;

public interface IDashboardService
{
    Task<ServiceResult<AdminDashboardDto>> GetAdminDashboardAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<OrganizerDashboardDto>> GetOrganizerDashboardAsync(CancellationToken cancellationToken = default);
}
