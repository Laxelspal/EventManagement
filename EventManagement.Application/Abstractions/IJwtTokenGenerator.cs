using EventManagement.Domain.Entities;

namespace EventManagement.Application.Abstractions;

public interface IJwtTokenGenerator
{
    /// <summary>
    /// Issues a signed access token for the given domain user.
    /// The subject and domain_user_id claims carry the domain User.Id; the role claim carries User.Role.
    /// </summary>
    (string Token, DateTime ExpiresAtUtc) Generate(User user);
}
