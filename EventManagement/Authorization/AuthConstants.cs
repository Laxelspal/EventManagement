namespace EventManagement.Authorization;

public static class AuthConstants
{
    public const string DomainUserIdClaim = "domain_user_id";
    public const string RoleClaim = "role";
    public const string SubjectClaim = "sub";
    public const string BearerScheme = "Bearer";
    public const string BearerSchemeLower = "bearer";
    public const string JwtFormat = "JWT";

    public static class Errors
    {
        public const string InvalidTokenUserIdentifier = "Token does not contain a valid user identifier.";
        public const string InactiveOrDeletedAccount = "User account is inactive or no longer exists.";
        public const string RoleChanged = "User role has changed. Please sign in again.";
        public const string ChallengeUnauthorized = "Authentication is required. Provide a valid, unexpired Bearer token.";
        public const string Forbidden = "You do not have permission to perform this action.";

        public const string InvalidPayload = "The request payload is invalid or malformed.";
        public const string InvalidArguments = "One or more request arguments are invalid.";
        public const string ResourceNotFound = "The requested resource was not found.";
        public const string UnauthorizedAccess = "Unauthorized access.";
        public const string ConcurrencyConflict = "The record was modified by another operation. Please refresh and try again.";
        public const string UniqueConstraintConflict = "A record with the same unique value already exists.";
        public const string ForeignKeyConflict = "The operation could not be completed because of a related data constraint.";
        public const string DatabaseError = "A database error occurred while processing your request.";
        public const string UnexpectedError = "An unexpected error occurred.";
    }
}
