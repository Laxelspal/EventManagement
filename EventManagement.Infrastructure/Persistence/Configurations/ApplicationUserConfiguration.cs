using EventManagement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventManagement.Infrastructure.Persistence.Configurations;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(a => a.DomainUserId)
            .IsRequired();

        builder.HasIndex(a => a.DomainUserId)
            .IsUnique();

        builder.HasOne(a => a.DomainUser)
            .WithOne()
            .HasForeignKey<ApplicationUser>(a => a.DomainUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasQueryFilter(a => !a.DomainUser.IsDeleted);
    }
}
