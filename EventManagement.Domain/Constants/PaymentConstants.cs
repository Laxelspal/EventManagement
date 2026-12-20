namespace EventManagement.Domain.Constants;

public static class PaymentConstants
{
    public const string SystemProviderName = "System";
    public const string SimulatedProviderName = "SimulatedGateway";
    public const string SimulatedReferencePrefix = "SIM";
    public const string FreeReferencePrefix = "FREE";
    public const string ReferenceDateFormat = "yyyyMMdd";
    public const string ReferenceAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public const int MaxIdempotencyKeyLength = 100;
    public const int MaxFailureReasonLength = 500;

    public const string DefaultRefundReason = "Registration cancelled.";
    public const string PendingCancelledReason = "Registration cancelled before payment completed.";
    public const string DefaultSimulatedFailureReason = "Payment was declined by the simulated payment gateway.";

    public static class Errors
    {
        public const string NotFoundFormat = "Payment '{0}' was not found.";
        public const string ProcessAuthRequired = "Authentication is required to process payments.";
        public const string InvalidSimulatedOutcome = "Invalid simulated payment outcome.";
        public const string IdempotencyKeyTooLong = "IdempotencyKey must be 100 characters or fewer.";
        public const string FailureReasonTooLong = "FailureReason must be 500 characters or fewer.";
        public const string PayForbidden = "You do not have permission to pay for this registration.";
        public const string CancelledRegistration = "Cannot process payment for a cancelled registration.";
        public const string CancelledEvent = "Cannot process payment for a cancelled event.";
        public const string AlreadyPaid = "Registration has already been paid.";
        public const string MethodRequiredForPaidEvent = "A valid payment method is required for paid events.";
        public const string FreeMethodInvalidForPaidEvent = "Payment method 'Free' is not valid for paid events.";
        public const string ViewForbidden = "You do not have permission to view this payment.";
        public const string ViewHistoryForbidden = "You do not have permission to view payment history for this registration.";
    }
}
