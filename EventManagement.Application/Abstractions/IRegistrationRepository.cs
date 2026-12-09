using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Registrations;
using EventManagement.Domain.Entities;

namespace EventManagement.Application.Abstractions;

public readonly record struct RegistrationScope(Guid? UserId = null, Guid? EventId = null);

public interface IRegistrationRepository : IRepository<Registration>
{
    Task AcquireEventLockAsync(Guid eventId, CancellationToken cancellationToken = default);
    Task AcquireRegistrationLockAsync(Guid registrationId, CancellationToken cancellationToken = default);
    Task<Registration?> GetByIdWithEventAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Registration?> GetByTicketCodeWithEventAsync(string ticketCode, CancellationToken cancellationToken = default);
    Task<bool> HasActiveRegistrationAsync(Guid eventId, Guid userId, CancellationToken cancellationToken = default);
    Task<bool> ExistsByTicketCodeAsync(string ticketCode, CancellationToken cancellationToken = default);
    Task<RegistrationDto?> GetDetailsByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResultDto<RegistrationDto>> SearchAsync(
        RegistrationQueryParameters query,
        RegistrationScope scope,
        CancellationToken cancellationToken = default);
}
