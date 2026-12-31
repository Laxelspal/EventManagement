using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Users;

// Public user shape without password hashes, security stamps, or credential data.
public sealed class UserSummaryDto
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public UserRole Role { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
}
