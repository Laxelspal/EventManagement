using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Auth;
using EventManagement.Application.DTOs.Users;

namespace EventManagement.Application.Abstractions;

public interface IAuthService
{
    Task<ServiceResult<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserSummaryDto>> GetCurrentUserAsync(CancellationToken cancellationToken = default);
}
