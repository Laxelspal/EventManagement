using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Events;

public sealed class EventDetailsDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string VenueName { get; init; } = string.Empty;
    public string? Address { get; init; }
    public string? City { get; init; }
    public bool IsOnline { get; init; }
    public string? OnlineUrl { get; init; }
    public string? ImageUrl { get; init; }
    public DateTime StartAtUtc { get; init; }
    public DateTime EndAtUtc { get; init; }
    public DateTime? RegistrationStartAtUtc { get; init; }
    public DateTime? RegistrationEndAtUtc { get; init; }
    public int Capacity { get; init; }
    public int RegisteredCount { get; init; }
    public int RemainingCapacity { get; init; }
    public bool IsCurrentUserRegistered { get; init; }
    public CurrentUserEventRegistrationDto? CurrentUserRegistration { get; init; }
    public decimal TicketPrice { get; init; }
    public string Currency { get; init; } = EventConstants.DefaultCurrency;
    public EventStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? LastModifiedAt { get; init; }

    public EventCategoryDto Category { get; init; } = null!;
    public EventOrganizerDto Organizer { get; init; } = null!;
}

public sealed class CurrentUserEventRegistrationDto
{
    public Guid Id { get; init; }
    public string TicketCode { get; init; } = string.Empty;
    public decimal UnitPrice { get; init; }
    public RegistrationStatus Status { get; init; }
    public DateTime RegisteredAtUtc { get; init; }
}

public sealed class EventCategoryDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public bool IsActive { get; init; }
}

public sealed class EventOrganizerDto
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
}
