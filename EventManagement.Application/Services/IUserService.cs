using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Users;

namespace EventManagement.Application.Services;

public interface IUserService
{
    Task<ServiceResult<PagedResultDto<UserSummaryDto>>> SearchAsync(
        UserQueryParameters query,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<UserDetailsDto>> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<UserDetailsDto>> CreateAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<UserDetailsDto>> UpdateProfileAsync(
        Guid id,
        UpdateUserProfileRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<UserDetailsDto>> UpdateStatusAsync(
        Guid id,
        UpdateUserStatusRequest request,
        CancellationToken cancellationToken = default);
}
