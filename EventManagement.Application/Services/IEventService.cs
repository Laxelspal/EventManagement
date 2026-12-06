using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;

namespace EventManagement.Application.Services;

public interface IEventService
{
    Task<PagedResult<EventListItemDto>> SearchAsync(EventQueryParameters query, CancellationToken cancellationToken = default);
    Task<EventDetailsDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<EventDetailsDto> CreateAsync(CreateEventRequest request, CancellationToken cancellationToken = default);
    Task<EventDetailsDto> UpdateAsync(Guid id, UpdateEventRequest request, CancellationToken cancellationToken = default);
    Task CancelAsync(Guid id, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
