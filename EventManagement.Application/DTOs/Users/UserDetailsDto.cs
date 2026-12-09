using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Users;

/// Detailed public user shape. Never contains password hashes, security stamps or other credential data.
public sealed class UserDetailsDto
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public UserRole Role { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? LastModifiedAt { get; init; }
    public int OrganizedEventsCount { get; init; }
    public int RegistrationsCount { get; init; }
}
