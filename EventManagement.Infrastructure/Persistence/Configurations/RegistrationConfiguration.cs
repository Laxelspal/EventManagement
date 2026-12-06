using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventManagement.Infrastructure.Persistence.Configurations;

public class RegistrationConfiguration : IEntityTypeConfiguration<Registration>
{
    public void Configure(EntityTypeBuilder<Registration> builder)
    {
        builder.ToTable("Registrations", t =>
            t.HasCheckConstraint("CK_Registrations_UnitPrice", "[UnitPrice] >= 0"));

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.TicketCode)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(r => r.UnitPrice)
            .HasPrecision(18, 2);

        builder.Property(r => r.Status)
            .HasConversion<int>();

        builder.Property(r => r.RegisteredAtUtc)
            .IsRequired();

        builder.Property(r => r.CancellationReason)
            .HasMaxLength(500);

        builder.HasIndex(r => r.TicketCode)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        // Enforce one active non-deleted registration per user per event while allowing re-registration after cancellation.
        builder.HasIndex(r => new { r.EventId, r.UserId })
            .IsUnique()
            .HasFilter($"[Status] <> {(int)RegistrationStatus.Cancelled} AND [IsDeleted] = 0")
            .HasDatabaseName("IX_Registrations_EventId_UserId_Active");

        builder.HasIndex(r => new { r.EventId, r.Status });
        builder.HasIndex(r => r.UserId);

        builder.HasOne(r => r.Event)
            .WithMany(e => e.Registrations)
            .HasForeignKey(r => r.EventId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.User)
            .WithMany(u => u.Registrations)
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
