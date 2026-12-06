using EventManagement.Domain.Common;
using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Entities;

public class Registration : BaseEntity
{
    public Guid EventId { get; set; }
    public Guid UserId { get; set; }

    public string TicketCode { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public RegistrationStatus Status { get; set; } = RegistrationStatus.Pending;

    public DateTime RegisteredAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancellationReason { get; set; }

    public Event Event { get; set; } = null!;
    public User User { get; set; } = null!;
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public Attendance? Attendance { get; set; }
}
