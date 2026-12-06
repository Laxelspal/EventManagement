using EventManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventManagement.Infrastructure.Persistence.Configurations;

public class AttendanceConfiguration : IEntityTypeConfiguration<Attendance>
{
    public void Configure(EntityTypeBuilder<Attendance> builder)
    {
        builder.ToTable("Attendances");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.Status)
            .HasConversion<int>();

        builder.Property(a => a.CheckedInAtUtc)
            .IsRequired();

        builder.Property(a => a.Notes)
            .HasMaxLength(500);

        builder.HasIndex(a => a.RegistrationId)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
        builder.HasIndex(a => a.CheckedInAtUtc);
        builder.HasIndex(a => a.CheckedInByUserId);

        builder.HasOne(a => a.Registration)
            .WithOne(r => r.Attendance)
            .HasForeignKey<Attendance>(a => a.RegistrationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.CheckedInByUser)
            .WithMany(u => u.CheckedInAttendances)
            .HasForeignKey(a => a.CheckedInByUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
