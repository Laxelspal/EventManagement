namespace EventManagement.Domain.Constants;

public static class AttendanceConstants
{
    public const string DefaultSortBy = "CheckedInAtUtc asc";

    public static class Errors
    {
        public const string CheckInAuthRequired = "Authentication is required to check in attendees.";
        public const string CheckOutAuthRequired = "Authentication is required to check out attendees.";
        public const string ViewAuthRequired = "Authentication is required to view attendance.";

        public const string CheckInForbidden = "You do not have permission to check in attendees for this event.";
        public const string CheckOutForbidden = "You do not have permission to check out attendees for this event.";
        public const string ViewForbidden = "You do not have permission to view attendance for this event.";

        public const string CheckInCancelledEvent = "Cannot check in attendees for a cancelled event.";
        public const string CheckOutCancelledEvent = "Cannot check out attendees for a cancelled event.";
        public const string CheckInCancelledRegistration = "Cannot check in a cancelled registration.";
        public const string RegistrationEventMismatch = "The registration does not belong to the specified event.";
        public const string AlreadyCheckedIn = "This registration has already been checked in.";
        public const string MustCheckInBeforeCheckOut = "Attendee must be checked in before checking out.";
        public const string AlreadyCheckedOut = "This registration has already been checked out.";
        public const string OnlyConfirmedCanCheckInFormat = "Only confirmed registrations can be checked in (current status: {0}).";
    }
}
