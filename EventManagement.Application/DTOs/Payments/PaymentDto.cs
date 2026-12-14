using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Payments;

public sealed class PaymentDto
{
    public Guid Id { get; init; }
    public Guid RegistrationId { get; init; }
    public string TicketCode { get; init; } = string.Empty;

    public Guid EventId { get; init; }
    public string EventTitle { get; init; } = string.Empty;

    public Guid UserId { get; init; }
    public string AttendeeFullName { get; init; } = string.Empty;
    public string AttendeeEmail { get; init; } = string.Empty;

    public decimal Amount { get; init; }
    public string Currency { get; init; } = EventConstants.DefaultCurrency;
    public PaymentStatus Status { get; init; }
    public PaymentMethod Method { get; init; }
    public string? Provider { get; init; }
    public string? TransactionReference { get; init; }

    public DateTime? PaidAtUtc { get; init; }
    public string? FailureReason { get; init; }
    public DateTime? RefundedAtUtc { get; init; }
    public string? RefundReason { get; init; }
    public DateTime CreatedAt { get; init; }

    public RegistrationStatus RegistrationStatus { get; init; }
}
