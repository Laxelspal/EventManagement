using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventManagement.Infrastructure.Persistence.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments", t =>
            t.HasCheckConstraint("CK_Payments_Amount", "[Amount] >= 0"));

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.Amount)
            .HasPrecision(18, 2);

        builder.Property(p => p.Currency)
            .HasMaxLength(3)
            .IsFixedLength()
            .IsRequired();

        builder.Property(p => p.Status)
            .HasConversion<int>();

        builder.Property(p => p.Method)
            .HasConversion<int>();

        builder.Property(p => p.Provider)
            .HasMaxLength(50);

        builder.Property(p => p.TransactionReference)
            .HasMaxLength(150);

        builder.Property(p => p.FailureReason)
            .HasMaxLength(500);

        builder.Property(p => p.RefundReason)
            .HasMaxLength(500);

        builder.Property(p => p.IdempotencyKey)
            .HasMaxLength(100);

        builder.HasIndex(p => p.TransactionReference)
            .IsUnique()
            .HasFilter("[TransactionReference] IS NOT NULL AND [IsDeleted] = 0");

        builder.HasIndex(p => p.RegistrationId)
            .IsUnique()
            .HasFilter($"[Status] = {(int)PaymentStatus.Succeeded} AND [IsDeleted] = 0")
            .HasDatabaseName("IX_Payments_RegistrationId_Succeeded");

        builder.HasIndex(p => new { p.RegistrationId, p.IdempotencyKey })
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL AND [IsDeleted] = 0")
            .HasDatabaseName("IX_Payments_RegistrationId_IdempotencyKey");

        builder.HasIndex(p => new { p.RegistrationId, p.Status });

        builder.HasOne(p => p.Registration)
            .WithMany(r => r.Payments)
            .HasForeignKey(p => p.RegistrationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
