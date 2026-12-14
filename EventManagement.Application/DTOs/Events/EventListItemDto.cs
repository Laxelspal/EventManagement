using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Events;

public sealed class EventListItemDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string VenueName { get; init; } = string.Empty;
    public string? City { get; init; }
    public bool IsOnline { get; init; }
    public string? ImageUrl { get; init; }
    public DateTime StartAtUtc { get; init; }
    public DateTime EndAtUtc { get; init; }
    public DateTime? RegistrationStartAtUtc { get; init; }
    public DateTime? RegistrationEndAtUtc { get; init; }
    public int Capacity { get; init; }
    public decimal TicketPrice { get; init; }
    public string Currency { get; init; } = EventConstants.DefaultCurrency;
    public EventStatus Status { get; init; }
    public Guid CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public Guid OrganizerId { get; init; }
    public string OrganizerName { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
}
