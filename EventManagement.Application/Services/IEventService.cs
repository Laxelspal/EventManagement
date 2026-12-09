using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;

namespace EventManagement.Application.Services;

public interface IEventService
{
    Task<ServiceResult<PagedResultDto<EventListItemDto>>> SearchAsync(EventQueryParameters query, CancellationToken cancellationToken = default);
    Task<ServiceResult<EventDetailsDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ServiceResult<EventDetailsDto>> CreateAsync(CreateEventRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<EventDetailsDto>> UpdateAsync(Guid id, UpdateEventRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<EventDetailsDto>> UpdateStatusAsync(Guid id, UpdateEventStatusRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<EventDetailsDto>> UploadImageAsync(Guid id, EventImageUpload upload, CancellationToken cancellationToken = default);
    Task<ServiceResult<EventDetailsDto>> DeleteImageAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ServiceResult> CancelAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ServiceResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
