using EventManagement.Application.Abstractions;
using System.Security.Claims;

namespace EventManagement.Services;

public sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{

    public Guid? UserId
    {
        get
        {
            var user = httpContextAccessor.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            var rawUserId = user.FindFirstValue("domain_user_id")
                ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? user.FindFirstValue("sub");

            return Guid.TryParse(rawUserId, out var userId) ? userId : null;
        }
    }

    public bool IsInRole(string role)
        => httpContextAccessor.HttpContext?.User.IsInRole(role) ?? false;
}
