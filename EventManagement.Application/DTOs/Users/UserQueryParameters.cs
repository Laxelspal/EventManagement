using EventManagement.Application.DTOs.Common;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Users;

public sealed class UserQueryParameters : PaginationDto
{
    public UserRole? Role { get; set; }
    public bool? IsActive { get; set; }
}
