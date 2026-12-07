namespace EventManagement.Application.DTOs.Dashboard;

public sealed class AdminDashboardDto
{
    public UserMetricsDto Users { get; init; } = new();
    public EventMetricsDto Events { get; init; } = new();
    public RegistrationMetricsDto Registrations { get; init; } = new();
    public RevenueMetricsDto Revenue { get; init; } = new();
}

public sealed class UserMetricsDto
{
    public int Total { get; init; }
    public int Active { get; init; }
    public int Inactive { get; init; }
    public int Admins { get; init; }
    public int Organizers { get; init; }
    public int Attendees { get; init; }
}

public sealed class EventMetricsDto
{
    public int Total { get; init; }
    public int Draft { get; init; }
    public int Published { get; init; }
    public int Cancelled { get; init; }
    public int Completed { get; init; }
}

public sealed class RegistrationMetricsDto
{
    public int Total { get; init; }
    public int Pending { get; init; }
    public int Confirmed { get; init; }
    public int Cancelled { get; init; }
    public int Waitlisted { get; init; }
}

public sealed class RevenueMetricsDto
{
    public decimal SimulatedTotal { get; init; }
    public decimal FromSucceededPayments { get; init; }
    public decimal FromUnpaidConfirmedRegistrations { get; init; }
    public int PaidRegistrationsCount { get; init; }
}
