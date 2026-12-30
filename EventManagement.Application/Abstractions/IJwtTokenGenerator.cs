using EventManagement.Domain.Entities;

namespace EventManagement.Application.Abstractions;

public interface IJwtTokenGenerator
{
    // Issues a signed access token with domain User.Id (sub, domain_user_id) and User.Role claims.
    (string Token, DateTime ExpiresAtUtc) Generate(User user);
}
