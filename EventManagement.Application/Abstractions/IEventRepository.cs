using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Domain.Entities;

namespace EventManagement.Application.Abstractions;

public interface IEventRepository : IRepository<Event>
{
    Task<Event?> GetDetailsByIdAsync(
        Guid id,
        EventVisibilityContext visibility,
        CancellationToken cancellationToken = default);

    Task<PagedResultDto<Event>> SearchAsync(
        EventQueryParameters query,
        EventVisibilityContext visibility,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsBySlugAsync(string slug, Guid? excludeEventId = null, CancellationToken cancellationToken = default);
    Task<bool> HasRegistrationsAsync(Guid eventId, CancellationToken cancellationToken = default);
    Task<int> GetActiveRegistrationCountAsync(Guid eventId, CancellationToken cancellationToken = default);
}
