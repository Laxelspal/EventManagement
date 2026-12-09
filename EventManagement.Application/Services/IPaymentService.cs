using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Payments;
using EventManagement.Domain.Entities;

namespace EventManagement.Application.Services;

public interface IPaymentService
{
    Task<ServiceResult<PaymentDto>> SimulateAsync(
        SimulatePaymentRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PaymentDto>> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<PaymentDto>>> GetByRegistrationIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResultDto<PaymentDto>>> GetMyPaymentsAsync(
        PaymentQueryParameters query,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResultDto<PaymentDto>>> SearchAsync(
        PaymentQueryParameters query,
        CancellationToken cancellationToken = default);

    Task RefundRegistrationPaymentsAsync(
        Registration registration,
        DateTime utcNow,
        CancellationToken cancellationToken = default);
}
