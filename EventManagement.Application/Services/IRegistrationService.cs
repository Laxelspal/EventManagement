using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Registrations;

namespace EventManagement.Application.Services;

public interface IRegistrationService
{
    Task<ServiceResult<RegistrationDto>> CreateAsync(
        CreateRegistrationRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResultDto<RegistrationDto>>> GetMyRegistrationsAsync(
        RegistrationQueryParameters query,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResultDto<RegistrationDto>>> GetEventRegistrationsAsync(
        Guid eventId,
        RegistrationQueryParameters query,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<RegistrationDto>> CancelAsync(
        Guid id,
        CancelRegistrationRequest? request,
        CancellationToken cancellationToken = default);
}
