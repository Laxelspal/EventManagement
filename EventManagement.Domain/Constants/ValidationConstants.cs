namespace EventManagement.Domain.Constants;

public static class ValidationConstants
{
    public const string DefaultSortExpression = "CreatedAt desc";

    public const string AuthenticationRequired = "Authentication is required.";
    public const string DefaultRequestFailed = "Request failed.";
    public const string DefaultUnauthorized = "Unauthorized.";
    public const string DefaultForbidden = "Forbidden.";
    public const string DefaultNotFound = "Not found.";
    public const string DefaultConflict = "Conflict.";
    public const string DefaultValidationFailed = "One or more validation errors occurred.";
    public const string InvalidValue = "Invalid value.";

    public const string EventIdRequired = "EventId is required.";
    public const string RegistrationIdRequired = "RegistrationId is required.";
    public const string RegistrationOrTicketRequired = "Either RegistrationId or TicketCode is required.";
    public const string EmailRequired = "Email is required.";
    public const string PasswordRequired = "Password is required.";
    public const string PasswordMismatch = "Password and confirmation password do not match.";
    public const string FullNameLength = "Full name must be between 2 and 150 characters.";
    public const string PhoneNumberLength = "Phone number must be at most 30 characters.";
    public const string IsActiveRequired = "IsActive is required.";
    public const string SkipNonNegative = "Skip must be greater than or equal to 0.";
    public const string TakeRange = "Take must be between 1 and 100.";
}
