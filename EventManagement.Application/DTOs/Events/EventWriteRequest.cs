using System.ComponentModel.DataAnnotations;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Events;

public class EventWriteRequest
{
    [Required]
    public Guid CategoryId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(4000)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(200)]
    public string VenueName { get; set; } = string.Empty;

    [MaxLength(300)]
    public string? Address { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    public bool IsOnline { get; set; }

    [MaxLength(500)]
    public string? OnlineUrl { get; set; }

    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    public DateTime? RegistrationStartAtUtc { get; set; }
    public DateTime? RegistrationEndAtUtc { get; set; }

    public int Capacity { get; set; }
    public decimal TicketPrice { get; set; }

    [MaxLength(EventConstants.IsoCurrencyCodeLength)]
    public string Currency { get; set; } = EventConstants.DefaultCurrency;

    public EventStatus? Status { get; set; }
}

public sealed class CreateEventRequest : EventWriteRequest
{
}

public sealed class UpdateEventRequest : EventWriteRequest
{
}
