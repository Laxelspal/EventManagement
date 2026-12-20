using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs.Users;

/// Admin-only payload for provisioning a new user account (e.g. an Organizer).
public sealed class CreateUserRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 8)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [Compare(nameof(Password), ErrorMessage = ValidationConstants.PasswordMismatch)]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Phone]
    [MaxLength(30)]
    public string? PhoneNumber { get; set; }

    [Required]
    public UserRole Role { get; set; } = UserRole.Organizer;
}
