using EventManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventManagement.Infrastructure.Persistence.Configurations;

public class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable("Events", t =>
        {
            t.HasCheckConstraint("CK_Events_Dates", "[EndAtUtc] > [StartAtUtc]");
            t.HasCheckConstraint(
                "CK_Events_RegistrationWindow",
                "([RegistrationStartAtUtc] IS NULL AND [RegistrationEndAtUtc] IS NULL) OR ([RegistrationStartAtUtc] IS NOT NULL AND [RegistrationEndAtUtc] IS NOT NULL AND [RegistrationEndAtUtc] > [RegistrationStartAtUtc] AND [RegistrationEndAtUtc] <= [StartAtUtc])");
            t.HasCheckConstraint("CK_Events_Capacity", "[Capacity] > 0");
            t.HasCheckConstraint("CK_Events_TicketPrice", "[TicketPrice] >= 0");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Title)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(e => e.Slug)
            .HasMaxLength(220)
            .IsRequired();

        builder.Property(e => e.Description)
            .HasMaxLength(4000)
            .IsRequired();

        builder.Property(e => e.VenueName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(e => e.Address)
            .HasMaxLength(300);

        builder.Property(e => e.City)
            .HasMaxLength(100);

        builder.Property(e => e.OnlineUrl)
            .HasMaxLength(500);

        builder.Property(e => e.ImageUrl)
            .HasMaxLength(500);

        builder.Property(e => e.ImagePublicId)
            .HasMaxLength(255);

        builder.Property(e => e.TicketPrice)
            .HasPrecision(18, 2);

        builder.Property(e => e.Currency)
            .HasMaxLength(3)
            .IsFixedLength()
            .IsRequired();

        builder.Property(e => e.Status)
            .HasConversion<int>();

        builder.HasIndex(e => e.Slug)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        builder.HasIndex(e => new { e.Status, e.StartAtUtc })
            .HasFilter("[IsDeleted] = 0");

        builder.HasIndex(e => new { e.CategoryId, e.StartAtUtc })
            .HasFilter("[IsDeleted] = 0");

        builder.HasIndex(e => e.OrganizerId);

        builder.HasOne(e => e.Category)
            .WithMany(c => c.Events)
            .HasForeignKey(e => e.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Organizer)
            .WithMany(u => u.OrganizedEvents)
            .HasForeignKey(e => e.OrganizerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
