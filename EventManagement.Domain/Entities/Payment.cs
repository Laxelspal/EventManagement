using EventManagement.Domain.Common;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Entities;

public class Payment : BaseEntity
{
    public Guid RegistrationId { get; set; }

    public decimal Amount { get; set; }
    public string Currency { get; set; } = EventConstants.DefaultCurrency;
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public PaymentMethod Method { get; set; }
    public string? Provider { get; set; }
    public string? TransactionReference { get; set; }

    public DateTime? PaidAtUtc { get; set; }
    public string? FailureReason { get; set; }
    public DateTime? RefundedAtUtc { get; set; }
    public string? RefundReason { get; set; }
    public string? IdempotencyKey { get; set; }

    public Registration Registration { get; set; } = null!;
}
