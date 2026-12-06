using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Users;

/// <summary>
/// Public user shape. Never contains password hashes, security stamps or other credential data.
/// </summary>
public sealed class UserSummaryDto
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public UserRole Role { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }

    public static UserSummaryDto FromEntity(User user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email,
        PhoneNumber = user.PhoneNumber,
        Role = user.Role,
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt
    };
}
