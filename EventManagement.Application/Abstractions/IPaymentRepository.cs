using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Payments;
using EventManagement.Domain.Entities;

namespace EventManagement.Application.Abstractions;

public readonly record struct PaymentScope(Guid? UserId = null);

public interface IPaymentRepository : IRepository<Payment>
{
    Task<Payment?> GetByIdempotencyKeyAsync(
        Guid registrationId,
        string idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<bool> HasSucceededPaymentAsync(
        Guid registrationId,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByTransactionReferenceAsync(
        string transactionReference,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Payment>> GetByRegistrationIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Payment>> GetHistoryByRegistrationIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken = default);

    Task<Payment?> GetDetailsByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<PagedResultDto<Payment>> SearchAsync(
        PaymentQueryParameters query,
        PaymentScope scope,
        CancellationToken cancellationToken = default);
}
