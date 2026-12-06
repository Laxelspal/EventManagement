using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Domain.Entities;

namespace EventManagement.Application.Abstractions;

public interface IEventRepository : IRepository<Event>
{
    Task<EventDetailsDto?> GetDetailsByIdAsync(
        Guid id,
        Guid? viewerOrganizerId,
        bool includeAllStatuses,
        CancellationToken cancellationToken = default);

    Task<PagedResult<EventListItemDto>> SearchAsync(
        EventQueryParameters query,
        Guid? viewerOrganizerId,
        bool includeAllStatuses,
        CancellationToken cancellationToken = default);
    Task<bool> ExistsBySlugAsync(string slug, Guid? excludeEventId = null, CancellationToken cancellationToken = default);
    Task<bool> HasRegistrationsAsync(Guid eventId, CancellationToken cancellationToken = default);
    Task<int> GetActiveRegistrationCountAsync(Guid eventId, CancellationToken cancellationToken = default);
}
