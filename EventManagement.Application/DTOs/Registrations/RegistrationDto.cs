using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Registrations;

public sealed class RegistrationDto
{
    public Guid Id { get; init; }
    public Guid EventId { get; init; }
    public string EventTitle { get; init; } = string.Empty;
    public string EventSlug { get; init; } = string.Empty;
    public DateTime EventStartAtUtc { get; init; }
    public DateTime EventEndAtUtc { get; init; }
    public string VenueName { get; init; } = string.Empty;
    public string? City { get; init; }
    public bool IsOnline { get; init; }
    public EventStatus EventStatus { get; init; }
    public string Currency { get; init; } = EventConstants.DefaultCurrency;

    public Guid UserId { get; init; }
    public string AttendeeFullName { get; init; } = string.Empty;
    public string AttendeeEmail { get; init; } = string.Empty;

    public string TicketCode { get; init; } = string.Empty;
    public decimal UnitPrice { get; init; }
    public RegistrationStatus Status { get; init; }
    public DateTime RegisteredAtUtc { get; init; }
    public DateTime? CancelledAtUtc { get; init; }
    public string? CancellationReason { get; init; }
}
