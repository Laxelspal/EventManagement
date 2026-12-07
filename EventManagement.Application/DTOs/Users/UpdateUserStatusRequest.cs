using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs.Users;

public sealed class UpdateUserStatusRequest
{
    [Required(ErrorMessage = "IsActive is required.")]
    public bool? IsActive { get; set; }
}
