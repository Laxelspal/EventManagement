using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Payments;
using EventManagement.Domain.Entities;

namespace EventManagement.Application.Abstractions;

public readonly record struct PaymentScope(Guid? UserId = null);

public sealed record PaymentAccessRecord(PaymentDto Payment, Guid EventOrganizerId);

public interface IPaymentRepository : IRepository<Payment>
{
    Task<PaymentDto?> GetByIdempotencyKeyAsync(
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

    Task<IReadOnlyList<PaymentDto>> GetHistoryByRegistrationIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken = default);

    Task<PaymentDto?> GetDetailsByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<PaymentAccessRecord?> GetAccessRecordByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<PagedResultDto<PaymentDto>> SearchAsync(
        PaymentQueryParameters query,
        PaymentScope scope,
        CancellationToken cancellationToken = default);
}
