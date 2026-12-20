using EventManagement.Domain.Constants;
using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs.Users;

public sealed class UpdateUserStatusRequest
{
    [Required(ErrorMessage = ValidationConstants.IsActiveRequired)]
    public bool? IsActive { get; set; }
}
