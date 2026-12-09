using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Attendance;

public sealed class AttendanceDto
{
    public Guid Id { get; init; }
    public Guid RegistrationId { get; init; }
    public Guid EventId { get; init; }
    public string EventTitle { get; init; } = string.Empty;
    public Guid UserId { get; init; }
    public string AttendeeFullName { get; init; } = string.Empty;
    public string AttendeeEmail { get; init; } = string.Empty;
    public string TicketCode { get; init; } = string.Empty;
    public RegistrationStatus RegistrationStatus { get; init; }
    public AttendanceStatus Status { get; init; }
    public DateTime CheckedInAtUtc { get; init; }
    public DateTime? CheckedOutAtUtc { get; init; }
    public Guid? CheckedInByUserId { get; init; }
    public string? CheckedInByName { get; init; }
    public string? Notes { get; init; }
}
