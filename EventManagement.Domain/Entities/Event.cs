using EventManagement.Domain.Common;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Entities;

public class Event : BaseEntity
{
    public Guid CategoryId { get; set; }
    public Guid OrganizerId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public string VenueName { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? City { get; set; }
    public bool IsOnline { get; set; }
    public string? OnlineUrl { get; set; }
    public string? ImageUrl { get; set; }
    public string? ImagePublicId { get; set; }

    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    public DateTime? RegistrationStartAtUtc { get; set; }
    public DateTime? RegistrationEndAtUtc { get; set; }
    public int Capacity { get; set; }
    public decimal TicketPrice { get; set; }
    public string Currency { get; set; } = EventConstants.DefaultCurrency;
    public EventStatus Status { get; set; } = EventStatus.Draft;

    public Category Category { get; set; } = null!;
    public User Organizer { get; set; } = null!;
    public ICollection<Registration> Registrations { get; set; } = new List<Registration>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
