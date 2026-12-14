using System.ComponentModel.DataAnnotations;
using EventManagement.Domain.Constants;

namespace EventManagement.Application.DTOs.Users;

public sealed class UpdateUserStatusRequest
{
    [Required(ErrorMessage = ValidationConstants.IsActiveRequired)]
    public bool? IsActive { get; set; }
}
