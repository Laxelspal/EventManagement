using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Dashboard;

public sealed class OrganizerDashboardDto
{
    public EventMetricsDto Events { get; init; } = new();
    public int TotalRegistrations { get; init; }
    public int ActiveRegistrations { get; init; }
    public int CancelledRegistrations { get; init; }
    public int TotalCapacity { get; init; }
    public int RemainingCapacity { get; init; }
    public int TotalAttendance { get; init; }
    public decimal SimulatedRevenue { get; init; }
    public IReadOnlyList<OrganizerEventSummaryDto> AssignedEvents { get; init; } = [];
}

public sealed class OrganizerEventSummaryDto
{
    public Guid EventId { get; init; }
    public string Title { get; init; } = string.Empty;
    public EventStatus Status { get; init; }
    public DateTime StartAtUtc { get; init; }
    public DateTime EndAtUtc { get; init; }
    public int Capacity { get; init; }
    public int ActiveRegistrations { get; init; }
    public int CancelledRegistrations { get; init; }
    public int RemainingCapacity { get; init; }
    public int AttendanceCount { get; init; }
    public decimal TicketPrice { get; init; }
    public string Currency { get; init; } = EventConstants.DefaultCurrency;
}
