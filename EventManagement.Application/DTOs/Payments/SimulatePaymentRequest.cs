using System.ComponentModel.DataAnnotations;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Payments;

public sealed class SimulatePaymentRequest
{
    [Required]
    public Guid RegistrationId { get; set; }

    public PaymentMethod? Method { get; set; }

    public SimulatedPaymentOutcome Outcome { get; set; } = SimulatedPaymentOutcome.Auto;

    [MaxLength(500)]
    public string? FailureReason { get; set; }

    [MaxLength(100)]
    public string? IdempotencyKey { get; set; }
}
