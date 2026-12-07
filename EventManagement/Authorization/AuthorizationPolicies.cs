namespace EventManagement.Authorization;

public static class AuthorizationPolicies
{
    public const string RequireAdmin = nameof(RequireAdmin);
    public const string RequireEventManager = nameof(RequireEventManager);
}
