using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Dashboard;
using EventManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class DashboardRepository : IDashboardRepository
{
    private readonly AppDbContext _dbContext;

    public DashboardRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<AdminDashboardDto> GetAdminDashboardAsync(CancellationToken cancellationToken = default)
    {
        var userGroups = await _dbContext.DomainUsers
            .AsNoTracking()
            .GroupBy(u => new { u.Role, u.IsActive })
            .Select(g => new { g.Key.Role, g.Key.IsActive, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var eventGroups = await _dbContext.Events
            .AsNoTracking()
            .GroupBy(e => e.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var registrationGroups = await _dbContext.Registrations
            .AsNoTracking()
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var succeededPaymentsRaw = await _dbContext.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Succeeded)
            .SumAsync(p => (double?)p.Amount, cancellationToken) ?? 0d;

        var succeededPaymentRegistrationsCount = await _dbContext.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Succeeded && p.Amount > 0)
            .Select(p => p.RegistrationId)
            .Distinct()
            .CountAsync(cancellationToken);

        var unpaidConfirmedRaw = await _dbContext.Registrations
            .AsNoTracking()
            .Where(r => r.Status == RegistrationStatus.Confirmed && !r.Payments.Any())
            .SumAsync(r => (double?)r.UnitPrice, cancellationToken) ?? 0d;

        var unpaidConfirmedPaidCount = await _dbContext.Registrations
            .AsNoTracking()
            .Where(r => r.Status == RegistrationStatus.Confirmed && r.UnitPrice > 0 && !r.Payments.Any())
            .CountAsync(cancellationToken);

        var fromSucceededPayments = ToCurrencyDecimal(succeededPaymentsRaw);
        var fromUnpaidConfirmed = ToCurrencyDecimal(unpaidConfirmedRaw);

        var users = new UserMetricsDto
        {
            Total = userGroups.Sum(x => x.Count),
            Active = userGroups.Where(x => x.IsActive).Sum(x => x.Count),
            Inactive = userGroups.Where(x => !x.IsActive).Sum(x => x.Count),
            Admins = userGroups.Where(x => x.Role == UserRole.Admin).Sum(x => x.Count),
            Organizers = userGroups.Where(x => x.Role == UserRole.Organizer).Sum(x => x.Count),
            Attendees = userGroups.Where(x => x.Role == UserRole.Attendee).Sum(x => x.Count)
        };

        var eventCountsByStatus = eventGroups.ToDictionary(x => x.Status, x => x.Count);
        var events = new EventMetricsDto
        {
            Total = eventGroups.Sum(x => x.Count),
            Draft = eventCountsByStatus.GetValueOrDefault(EventStatus.Draft),
            Published = eventCountsByStatus.GetValueOrDefault(EventStatus.Published),
            Cancelled = eventCountsByStatus.GetValueOrDefault(EventStatus.Cancelled),
            Completed = eventCountsByStatus.GetValueOrDefault(EventStatus.Completed)
        };

        var registrationCountsByStatus = registrationGroups.ToDictionary(x => x.Status, x => x.Count);
        var registrations = new RegistrationMetricsDto
        {
            Total = registrationGroups.Sum(x => x.Count),
            Pending = registrationCountsByStatus.GetValueOrDefault(RegistrationStatus.Pending),
            Confirmed = registrationCountsByStatus.GetValueOrDefault(RegistrationStatus.Confirmed),
            Cancelled = registrationCountsByStatus.GetValueOrDefault(RegistrationStatus.Cancelled),
            Waitlisted = registrationCountsByStatus.GetValueOrDefault(RegistrationStatus.Waitlisted)
        };

        var revenue = new RevenueMetricsDto
        {
            SimulatedTotal = fromSucceededPayments + fromUnpaidConfirmed,
            FromSucceededPayments = fromSucceededPayments,
            FromUnpaidConfirmedRegistrations = fromUnpaidConfirmed,
            PaidRegistrationsCount = succeededPaymentRegistrationsCount + unpaidConfirmedPaidCount
        };

        return new AdminDashboardDto
        {
            Users = users,
            Events = events,
            Registrations = registrations,
            Revenue = revenue
        };
    }

    public async Task<OrganizerDashboardDto> GetOrganizerDashboardAsync(
        Guid organizerId,
        CancellationToken cancellationToken = default)
    {
        var eventProjections = await _dbContext.Events
            .AsNoTracking()
            .Where(e => e.OrganizerId == organizerId)
            .OrderBy(e => e.StartAtUtc)
            .Select(e => new
            {
                e.Id,
                e.Title,
                e.Status,
                e.StartAtUtc,
                e.EndAtUtc,
                e.Capacity,
                ActiveRegistrations = e.Registrations.Count(r => r.Status != RegistrationStatus.Cancelled),
                CancelledRegistrations = e.Registrations.Count(r => r.Status == RegistrationStatus.Cancelled),
                AttendanceCount = e.Registrations.Count(
                    r => r.Status != RegistrationStatus.Cancelled && r.Attendance != null),
                e.TicketPrice,
                e.Currency
            })
            .ToListAsync(cancellationToken);

        var assignedEvents = eventProjections
            .Select(e => new OrganizerEventSummaryDto
            {
                EventId = e.Id,
                Title = e.Title,
                Status = e.Status,
                StartAtUtc = e.StartAtUtc,
                EndAtUtc = e.EndAtUtc,
                Capacity = e.Capacity,
                ActiveRegistrations = e.ActiveRegistrations,
                CancelledRegistrations = e.CancelledRegistrations,
                RemainingCapacity = Math.Max(0, e.Capacity - e.ActiveRegistrations),
                AttendanceCount = e.AttendanceCount,
                TicketPrice = e.TicketPrice,
                Currency = e.Currency
            })
            .ToList();

        var succeededPaymentsRaw = await _dbContext.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Succeeded && p.Registration.Event.OrganizerId == organizerId)
            .SumAsync(p => (double?)p.Amount, cancellationToken) ?? 0d;

        var unpaidConfirmedRaw = await _dbContext.Registrations
            .AsNoTracking()
            .Where(r => r.Event.OrganizerId == organizerId &&
                        r.Status == RegistrationStatus.Confirmed &&
                        !r.Payments.Any())
            .SumAsync(r => (double?)r.UnitPrice, cancellationToken) ?? 0d;

        var events = new EventMetricsDto
        {
            Total = assignedEvents.Count,
            Draft = assignedEvents.Count(e => e.Status == EventStatus.Draft),
            Published = assignedEvents.Count(e => e.Status == EventStatus.Published),
            Cancelled = assignedEvents.Count(e => e.Status == EventStatus.Cancelled),
            Completed = assignedEvents.Count(e => e.Status == EventStatus.Completed)
        };

        var activeRegistrations = assignedEvents.Sum(e => e.ActiveRegistrations);
        var cancelledRegistrations = assignedEvents.Sum(e => e.CancelledRegistrations);

        return new OrganizerDashboardDto
        {
            Events = events,
            TotalRegistrations = activeRegistrations + cancelledRegistrations,
            ActiveRegistrations = activeRegistrations,
            CancelledRegistrations = cancelledRegistrations,
            TotalCapacity = assignedEvents.Sum(e => e.Capacity),
            RemainingCapacity = assignedEvents.Sum(e => e.RemainingCapacity),
            TotalAttendance = assignedEvents.Sum(e => e.AttendanceCount),
            SimulatedRevenue = ToCurrencyDecimal(succeededPaymentsRaw) + ToCurrencyDecimal(unpaidConfirmedRaw),
            AssignedEvents = assignedEvents
        };
    }

    private static decimal ToCurrencyDecimal(double value)
        => Math.Round((decimal)value, 2, MidpointRounding.AwayFromZero);
}
