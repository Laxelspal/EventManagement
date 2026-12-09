using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Inputs;

public sealed class CreateUserInput
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public UserRole Role { get; set; } = UserRole.Attendee;
}
