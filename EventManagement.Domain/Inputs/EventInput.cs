using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Inputs;

public abstract class EventInput
{
    public Guid CategoryId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string VenueName { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? City { get; set; }
    public bool IsOnline { get; set; }
    public string? OnlineUrl { get; set; }
    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    public DateTime? RegistrationStartAtUtc { get; set; }
    public DateTime? RegistrationEndAtUtc { get; set; }
    public int Capacity { get; set; }
    public decimal TicketPrice { get; set; }
    public string Currency { get; set; } = EventConstants.DefaultCurrency;
    public EventStatus? Status { get; set; }
}
