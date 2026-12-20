namespace EventManagement.Domain.Constants;

public static class RegistrationConstants
{
    public const string DefaultSortBy = "RegisteredAtUtc desc";
    public const string TicketPrefix = "TKT";
    public const string TicketDateFormat = "yyyyMMdd";
    public const string TicketAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static class Errors
    {
        public const string RegisterAuthRequired = "Authentication is required to register for an event.";
        public const string NotFound = "Registration was not found.";
        public const string NotFoundByIdFormat = "Registration '{0}' was not found.";
        public const string CancelledEvent = "Cannot register for a cancelled event.";
        public const string EventNotPublished = "Event is not published and cannot accept registrations.";
        public const string WindowNotStarted = "Registration window has not started yet.";
        public const string WindowClosed = "Registration window has closed.";
        public const string EventAlreadyStarted = "Registration is closed because the event has already started.";
        public const string DuplicateActiveRegistration = "You already have an active registration for this event.";
        public const string CapacityReached = "Event has reached maximum capacity.";
        public const string ViewEventRegistrationsForbidden = "You do not have permission to view registrations for this event.";
        public const string CancelForbidden = "You do not have permission to cancel this registration.";
        public const string AlreadyCancelled = "Registration is already cancelled.";
    }
}
