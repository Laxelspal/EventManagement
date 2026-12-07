using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Users;

/// Internal request DTO passed to IIdentityUserProvisioner so AuthService and UserService share one transactional provisioning path.
public sealed class CreateIdentityUserRequest
{
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string ConfirmPassword { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public UserRole Role { get; init; } = UserRole.Attendee;
}
