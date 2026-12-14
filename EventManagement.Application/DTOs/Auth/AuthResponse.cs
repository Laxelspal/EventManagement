using EventManagement.Application.DTOs.Users;
using EventManagement.Domain.Constants;

namespace EventManagement.Application.DTOs.Auth;

public sealed class AuthResponse
{
    public string AccessToken { get; init; } = string.Empty;
    public string TokenType { get; init; } = UserConstants.BearerTokenType;
    public DateTime ExpiresAtUtc { get; init; }
    public UserSummaryDto User { get; init; } = null!;
}
