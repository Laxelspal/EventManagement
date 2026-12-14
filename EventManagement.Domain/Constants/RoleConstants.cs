using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Constants;

public static class RoleConstants
{
    public const string Admin = nameof(UserRole.Admin);
    public const string Organizer = nameof(UserRole.Organizer);
    public const string Attendee = nameof(UserRole.Attendee);
}
