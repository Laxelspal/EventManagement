namespace EventManagement.Domain.Constants;

public static class UserConstants
{
    public const string DefaultSortBy = "CreatedAt asc, FullName asc";
    public const string BearerTokenType = "Bearer";

    public const int MinFullNameLength = 2;
    public const int MaxFullNameLength = 150;
    public const int MaxPhoneNumberLength = 30;

    public static class Errors
    {
        public const string UserIdClaimRequired = "Authenticated user identifier claim is required.";
        public const string InvalidCredentials = "Invalid email or password.";
        public const string DuplicateEmail = "An account with this email already exists.";
        public const string AccountLocked = "Account is temporarily locked due to failed login attempts. Try again later.";
        public const string AccountDeactivated = "Account is deactivated. Contact an administrator.";
        public const string UserNotFound = "User was not found.";
        public const string UserNotFoundByIdFormat = "User '{0}' was not found.";
        public const string RegistrationFailedValidation = "User registration failed due to validation errors.";

        public const string InvalidRoleFilter = "Invalid user role filter.";
        public const string InvalidRole = "Invalid user role.";
        public const string ViewProfileForbidden = "You do not have permission to view this user profile.";
        public const string UpdateProfileForbidden = "You do not have permission to update this user profile.";
        public const string OnlyAdminsCanChangeRoles = "Only administrators can change user roles.";
        public const string AdminCannotDemoteSelf = "Administrators cannot demote their own role.";
        public const string AdminCannotDeactivateSelf = "Administrators cannot deactivate their own account.";

        public const string AdminDashboardForbidden = "Admin access is required to view this dashboard.";
        public const string OrganizerDashboardForbidden = "Organizer or Admin access is required to view this dashboard.";
    }
}
