using EventManagement.Application.DTOs.Dashboard;

namespace EventManagement.Application.Abstractions;

public interface IDashboardRepository
{
    Task<AdminDashboardDto> GetAdminDashboardAsync(CancellationToken cancellationToken = default);
    Task<OrganizerDashboardDto> GetOrganizerDashboardAsync(Guid organizerId, CancellationToken cancellationToken = default);
}
