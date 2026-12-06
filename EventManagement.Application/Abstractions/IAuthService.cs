using EventManagement.Application.DTOs.Auth;
using EventManagement.Application.DTOs.Users;

namespace EventManagement.Application.Abstractions;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<UserSummaryDto> GetCurrentUserAsync(CancellationToken cancellationToken = default);
}
