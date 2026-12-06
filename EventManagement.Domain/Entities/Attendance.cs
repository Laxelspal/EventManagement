using EventManagement.Domain.Common;
using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Entities;

public class Attendance : BaseEntity
{
    public Guid RegistrationId { get; set; }
    public Guid? CheckedInByUserId { get; set; }

    public AttendanceStatus Status { get; set; } = AttendanceStatus.CheckedIn;
    public DateTime CheckedInAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CheckedOutAtUtc { get; set; }
    public string? Notes { get; set; }

    public Registration Registration { get; set; } = null!;
    public User? CheckedInByUser { get; set; }
}
