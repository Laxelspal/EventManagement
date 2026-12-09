using System.Security.Cryptography;
using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Payments;

namespace EventManagement.Application.Services;

public sealed class SimulatedPaymentGateway : IPaymentSimulator
{
    private const string ReferenceAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const string ProviderName = "SimulatedGateway";
    private const string DefaultFailureReason = "Payment was declined by the simulated payment gateway.";

    public PaymentSimulationOutcome Simulate(PaymentSimulationInput input)
    {
        if (input.Outcome == SimulatedPaymentOutcome.Fail)
        {
            var reason = string.IsNullOrWhiteSpace(input.FailureReason)
                ? DefaultFailureReason
                : input.FailureReason.Trim();

            return new PaymentSimulationOutcome(
                Succeeded: false,
                Provider: ProviderName,
                FailureReason: reason);
        }

        // Auto and Succeed resolve deterministically on the server side.
        return new PaymentSimulationOutcome(
            Succeeded: true,
            Provider: ProviderName,
            FailureReason: null);
    }

    public string GenerateTransactionReference(DateTime utcNow, string prefix = "SIM")
    {
        var datePart = utcNow.ToString("yyyyMMdd");
        var token = RandomNumberGenerator.GetString(ReferenceAlphabet, 10);
        return $"{prefix}-{datePart}-{token}";
    }
}
