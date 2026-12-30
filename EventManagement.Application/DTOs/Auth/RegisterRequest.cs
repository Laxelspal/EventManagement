using EventManagement.Domain.Constants;
using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs.Auth;

// Public self-registration payload; every self-registered account is created as an Attendee.
public sealed class RegisterRequest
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
}
