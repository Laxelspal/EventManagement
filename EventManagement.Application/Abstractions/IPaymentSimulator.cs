using EventManagement.Application.DTOs.Payments;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Abstractions;

public sealed record PaymentSimulationInput(
    PaymentMethod Method,
    SimulatedPaymentOutcome Outcome,
    string? FailureReason);

public sealed record PaymentSimulationOutcome(
    bool Succeeded,
    string Provider,
    string? FailureReason);

public interface IPaymentSimulator
{
    PaymentSimulationOutcome Simulate(PaymentSimulationInput input);
    string GenerateTransactionReference(DateTime utcNow, string prefix = PaymentConstants.SimulatedReferencePrefix);
}
