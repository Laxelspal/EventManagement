using EventManagement.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace EventManagement.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser()
    {
        Id = Guid.CreateVersion7();
    }

    public Guid DomainUserId { get; set; }
    public User DomainUser { get; set; } = null!;
}
