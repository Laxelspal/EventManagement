using System.Net;
using System.Net.Http.Json;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Dashboard;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Tests.TestInfrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace EventManagement.Tests;

public sealed class DashboardApiTests
{
    [Fact]
    public async Task AdminDashboard_Enforces_Admin_Only_Authorization()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        using var guestClient = factory.CreateClientAs(null);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);

        var guestResp = await guestClient.GetAsync("/api/dashboard/admin");
        Assert.Equal(HttpStatusCode.Unauthorized, guestResp.StatusCode);

        var attendeeResp = await attendeeClient.GetAsync("/api/dashboard/admin");
        Assert.Equal(HttpStatusCode.Forbidden, attendeeResp.StatusCode);

        var organizerResp = await organizerClient.GetAsync("/api/dashboard/admin");
        Assert.Equal(HttpStatusCode.Forbidden, organizerResp.StatusCode);
    }

    [Fact]
    public async Task AdminDashboard_Handles_Empty_Dataset_Correctly()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);

        var response = await adminClient.GetAsync("/api/dashboard/admin");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<AdminDashboardDto>>();
        Assert.NotNull(envelope);
        Assert.True(envelope!.Success);
        Assert.NotNull(envelope.Data);

        var data = envelope.Data!;
        // Default seeded users from CustomWebApplicationFactory: 1 Admin, 2 Organizers, 1 Attendee (all active)
        Assert.Equal(4, data.Users.Total);
        Assert.Equal(4, data.Users.Active);
        Assert.Equal(0, data.Users.Inactive);
        Assert.Equal(1, data.Users.Admins);
        Assert.Equal(2, data.Users.Organizers);
        Assert.Equal(1, data.Users.Attendees);

        Assert.Equal(0, data.Events.Total);
        Assert.Equal(0, data.Events.Draft);
        Assert.Equal(0, data.Events.Published);
        Assert.Equal(0, data.Events.Cancelled);
        Assert.Equal(0, data.Events.Completed);

        Assert.Equal(0, data.Registrations.Total);
        Assert.Equal(0, data.Registrations.Pending);
        Assert.Equal(0, data.Registrations.Confirmed);
        Assert.Equal(0, data.Registrations.Cancelled);
        Assert.Equal(0, data.Registrations.Waitlisted);

        Assert.Equal(0m, data.Revenue.SimulatedTotal);
        Assert.Equal(0m, data.Revenue.FromSucceededPayments);
        Assert.Equal(0m, data.Revenue.FromUnpaidConfirmedRegistrations);
        Assert.Equal(0, data.Revenue.PaidRegistrationsCount);
    }

    [Fact]
    public async Task AdminDashboard_Returns_Accurate_Statistics_And_Simulated_Revenue()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var extraAttendee1 = new User
            {
                FullName = "Attendee Two",
                Email = "att2@test.local",
                Role = UserRole.Attendee,
                IsActive = true
            };
            var extraAttendee2 = new User
            {
                FullName = "Inactive Attendee",
                Email = "inactive@test.local",
                Role = UserRole.Attendee,
                IsActive = false
            };
            db.DomainUsers.AddRange(extraAttendee1, extraAttendee2);

            var category = new Category { Name = "Conferences", Slug = "conferences", IsActive = true };
            db.Categories.Add(category);

            var utcNow = DateTime.UtcNow;
            var draftEvent = CreateEventEntity(category.Id, factory.OrganizerAId, "Draft Conf", "draft-conf", EventStatus.Draft, 50, 100m, utcNow.AddDays(5));
            var publishedEvent = CreateEventEntity(category.Id, factory.OrganizerAId, "Published Conf", "pub-conf", EventStatus.Published, 50, 100m, utcNow.AddDays(10));
            var cancelledEvent = CreateEventEntity(category.Id, factory.OrganizerBId, "Cancelled Conf", "cancel-conf", EventStatus.Cancelled, 20, 50m, utcNow.AddDays(12));
            var completedEvent = CreateEventEntity(category.Id, factory.OrganizerBId, "Completed Conf", "done-conf", EventStatus.Completed, 30, 75m, utcNow.AddDays(-5));
            db.Events.AddRange(draftEvent, publishedEvent, cancelledEvent, completedEvent);

            // Registration 1: Confirmed with Succeeded payment ($100) + earlier Failed attempt ($100) -> counts $100 once
            var regPaidSucceeded = new Registration
            {
                EventId = publishedEvent.Id,
                UserId = factory.AttendeeId,
                TicketCode = "TKT-DASH-001",
                UnitPrice = 100m,
                Status = RegistrationStatus.Confirmed
            };
            // Registration 2: Confirmed with NO payment rows ($75) -> hybrid fallback counts $75
            var regConfirmedUnpaid = new Registration
            {
                EventId = completedEvent.Id,
                UserId = extraAttendee1.Id,
                TicketCode = "TKT-DASH-002",
                UnitPrice = 75m,
                Status = RegistrationStatus.Confirmed
            };
            // Registration 3: Cancelled with Refunded payment ($100) -> counts $0
            var regCancelledRefunded = new Registration
            {
                EventId = publishedEvent.Id,
                UserId = extraAttendee2.Id,
                TicketCode = "TKT-DASH-003",
                UnitPrice = 100m,
                Status = RegistrationStatus.Cancelled,
                CancelledAtUtc = utcNow
            };
            // Registration 4: Pending with Pending payment ($100) -> counts $0
            var regPending = new Registration
            {
                EventId = publishedEvent.Id,
                UserId = extraAttendee1.Id,
                TicketCode = "TKT-DASH-004",
                UnitPrice = 100m,
                Status = RegistrationStatus.Pending
            };
            db.Registrations.AddRange(regPaidSucceeded, regConfirmedUnpaid, regCancelledRefunded, regPending);

            db.Payments.AddRange(
                new Payment
                {
                    RegistrationId = regPaidSucceeded.Id,
                    Amount = 100m,
                    Status = PaymentStatus.Failed,
                    Method = PaymentMethod.Card,
                    TransactionReference = "TXN-FAIL-1"
                },
                new Payment
                {
                    RegistrationId = regPaidSucceeded.Id,
                    Amount = 100m,
                    Status = PaymentStatus.Succeeded,
                    Method = PaymentMethod.Card,
                    TransactionReference = "TXN-OK-1",
                    PaidAtUtc = utcNow
                },
                new Payment
                {
                    RegistrationId = regCancelledRefunded.Id,
                    Amount = 100m,
                    Status = PaymentStatus.Refunded,
                    Method = PaymentMethod.Card,
                    TransactionReference = "TXN-REF-1"
                },
                new Payment
                {
                    RegistrationId = regPending.Id,
                    Amount = 100m,
                    Status = PaymentStatus.Pending,
                    Method = PaymentMethod.Card,
                    TransactionReference = "TXN-PEND-1"
                });

            await db.SaveChangesAsync();
        }

        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        var response = await adminClient.GetAsync("/api/dashboard/admin");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<AdminDashboardDto>>();
        Assert.True(envelope!.Success);
        var data = envelope.Data!;

        Assert.Equal(6, data.Users.Total);
        Assert.Equal(5, data.Users.Active);
        Assert.Equal(1, data.Users.Inactive);
        Assert.Equal(1, data.Users.Admins);
        Assert.Equal(2, data.Users.Organizers);
        Assert.Equal(3, data.Users.Attendees);

        Assert.Equal(4, data.Events.Total);
        Assert.Equal(1, data.Events.Draft);
        Assert.Equal(1, data.Events.Published);
        Assert.Equal(1, data.Events.Cancelled);
        Assert.Equal(1, data.Events.Completed);

        Assert.Equal(4, data.Registrations.Total);
        Assert.Equal(1, data.Registrations.Pending);
        Assert.Equal(2, data.Registrations.Confirmed);
        Assert.Equal(1, data.Registrations.Cancelled);
        Assert.Equal(0, data.Registrations.Waitlisted);

        Assert.Equal(100m, data.Revenue.FromSucceededPayments);
        Assert.Equal(75m, data.Revenue.FromUnpaidConfirmedRegistrations);
        Assert.Equal(175m, data.Revenue.SimulatedTotal);
        Assert.Equal(2, data.Revenue.PaidRegistrationsCount);
    }

    [Fact]
    public async Task OrganizerDashboard_Enforces_EventManager_Authorization()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        using var guestClient = factory.CreateClientAs(null);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var guestResp = await guestClient.GetAsync("/api/dashboard/organizer");
        Assert.Equal(HttpStatusCode.Unauthorized, guestResp.StatusCode);

        var attendeeResp = await attendeeClient.GetAsync("/api/dashboard/organizer");
        Assert.Equal(HttpStatusCode.Forbidden, attendeeResp.StatusCode);
    }

    [Fact]
    public async Task OrganizerDashboard_Handles_Empty_Assigned_Events_Correctly()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);

        var response = await organizerClient.GetAsync("/api/dashboard/organizer");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<OrganizerDashboardDto>>();
        Assert.True(envelope!.Success);
        var data = envelope.Data!;

        Assert.Equal(0, data.Events.Total);
        Assert.Equal(0, data.TotalRegistrations);
        Assert.Equal(0, data.ActiveRegistrations);
        Assert.Equal(0, data.CancelledRegistrations);
        Assert.Equal(0, data.TotalCapacity);
        Assert.Equal(0, data.RemainingCapacity);
        Assert.Equal(0, data.TotalAttendance);
        Assert.Equal(0m, data.SimulatedRevenue);
        Assert.Empty(data.AssignedEvents);
    }

    [Fact]
    public async Task OrganizerDashboard_Isolates_Data_And_Calculates_Capacity_Attendance_And_Revenue()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        Guid orgAEvent1Id;
        Guid orgAEvent2Id;
        Guid orgBEventId;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var attendee2 = new User
            {
                FullName = "Second Attendee",
                Email = "att-second@test.local",
                Role = UserRole.Attendee
            };
            var attendee3 = new User
            {
                FullName = "Third Attendee",
                Email = "att-third@test.local",
                Role = UserRole.Attendee
            };
            db.DomainUsers.AddRange(attendee2, attendee3);

            var category = new Category { Name = "Workshops", Slug = "workshops", IsActive = true };
            db.Categories.Add(category);

            var utcNow = DateTime.UtcNow;
            var orgAEvent1 = CreateEventEntity(category.Id, factory.OrganizerAId, "Org A Workshop", "org-a-workshop", EventStatus.Published, 10, 50m, utcNow.AddDays(5));
            var orgAEvent2 = CreateEventEntity(category.Id, factory.OrganizerAId, "Org A Draft", "org-a-draft", EventStatus.Draft, 20, 0m, utcNow.AddDays(10));
            var orgBEvent = CreateEventEntity(category.Id, factory.OrganizerBId, "Org B Summit", "org-b-summit", EventStatus.Published, 100, 200m, utcNow.AddDays(7));
            db.Events.AddRange(orgAEvent1, orgAEvent2, orgBEvent);

            orgAEvent1Id = orgAEvent1.Id;
            orgAEvent2Id = orgAEvent2.Id;
            orgBEventId = orgBEvent.Id;

            // Organizer A registrations: 2 active (1 with succeeded payment, 1 unpaid confirmed) + 1 cancelled
            var regA1 = new Registration
            {
                EventId = orgAEvent1.Id,
                UserId = factory.AttendeeId,
                TicketCode = "TKT-ORGA-001",
                UnitPrice = 50m,
                Status = RegistrationStatus.Confirmed
            };
            var regA2 = new Registration
            {
                EventId = orgAEvent1.Id,
                UserId = attendee2.Id,
                TicketCode = "TKT-ORGA-002",
                UnitPrice = 50m,
                Status = RegistrationStatus.Confirmed
            };
            var regA3Cancelled = new Registration
            {
                EventId = orgAEvent1.Id,
                UserId = attendee3.Id,
                TicketCode = "TKT-ORGA-003",
                UnitPrice = 50m,
                Status = RegistrationStatus.Cancelled,
                CancelledAtUtc = utcNow
            };

            // Organizer B registration: 1 active ($200) + attendance — must NEVER leak into Organizer A
            var regB1 = new Registration
            {
                EventId = orgBEvent.Id,
                UserId = factory.AttendeeId,
                TicketCode = "TKT-ORGB-001",
                UnitPrice = 200m,
                Status = RegistrationStatus.Confirmed
            };
            db.Registrations.AddRange(regA1, regA2, regA3Cancelled, regB1);

            db.Payments.Add(new Payment
            {
                RegistrationId = regA1.Id,
                Amount = 50m,
                Status = PaymentStatus.Succeeded,
                Method = PaymentMethod.Card,
                TransactionReference = "TXN-ORGA-1",
                PaidAtUtc = utcNow
            });

            db.Attendances.AddRange(
                new Attendance
                {
                    RegistrationId = regA1.Id,
                    CheckedInByUserId = factory.OrganizerAId,
                    Status = AttendanceStatus.CheckedIn,
                    CheckedInAtUtc = utcNow
                },
                new Attendance
                {
                    RegistrationId = regB1.Id,
                    CheckedInByUserId = factory.OrganizerBId,
                    Status = AttendanceStatus.CheckedIn,
                    CheckedInAtUtc = utcNow
                });

            await db.SaveChangesAsync();
        }

        // Verify Organizer A
        using var organizerAClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        var respA = await organizerAClient.GetAsync("/api/dashboard/organizer");
        Assert.Equal(HttpStatusCode.OK, respA.StatusCode);

        var envA = await respA.Content.ReadFromJsonAsync<ApiResponse<OrganizerDashboardDto>>();
        Assert.True(envA!.Success);
        var dataA = envA.Data!;

        Assert.Equal(2, dataA.Events.Total);
        Assert.Equal(1, dataA.Events.Published);
        Assert.Equal(1, dataA.Events.Draft);
        Assert.Equal(3, dataA.TotalRegistrations);
        Assert.Equal(2, dataA.ActiveRegistrations);
        Assert.Equal(1, dataA.CancelledRegistrations);
        Assert.Equal(30, dataA.TotalCapacity);
        Assert.Equal(28, dataA.RemainingCapacity);
        Assert.Equal(1, dataA.TotalAttendance);
        Assert.Equal(100m, dataA.SimulatedRevenue);

        Assert.Equal(2, dataA.AssignedEvents.Count);
        Assert.DoesNotContain(dataA.AssignedEvents, e => e.EventId == orgBEventId);

        var workshop = Assert.Single(dataA.AssignedEvents, e => e.EventId == orgAEvent1Id);
        Assert.Equal(10, workshop.Capacity);
        Assert.Equal(2, workshop.ActiveRegistrations);
        Assert.Equal(1, workshop.CancelledRegistrations);
        Assert.Equal(8, workshop.RemainingCapacity);
        Assert.Equal(1, workshop.AttendanceCount);

        var draft = Assert.Single(dataA.AssignedEvents, e => e.EventId == orgAEvent2Id);
        Assert.Equal(20, draft.RemainingCapacity);
        Assert.Equal(0, draft.AttendanceCount);

        // Verify Organizer B sees only their own event
        using var organizerBClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerBId);
        var respB = await organizerBClient.GetAsync("/api/dashboard/organizer");
        Assert.Equal(HttpStatusCode.OK, respB.StatusCode);

        var envB = await respB.Content.ReadFromJsonAsync<ApiResponse<OrganizerDashboardDto>>();
        Assert.True(envB!.Success);
        var dataB = envB.Data!;

        Assert.Equal(1, dataB.Events.Total);
        Assert.Single(dataB.AssignedEvents);
        Assert.Equal(orgBEventId, dataB.AssignedEvents[0].EventId);
        Assert.Equal(99, dataB.RemainingCapacity);
        Assert.Equal(1, dataB.TotalAttendance);
        Assert.Equal(200m, dataB.SimulatedRevenue);
    }

    private static Event CreateEventEntity(
        Guid categoryId,
        Guid organizerId,
        string title,
        string slug,
        EventStatus status,
        int capacity,
        decimal price,
        DateTime startAtUtc) => new()
    {
        CategoryId = categoryId,
        OrganizerId = organizerId,
        Title = title,
        Slug = slug,
        Description = $"{title} description",
        VenueName = "Main Hall",
        City = "Seattle",
        IsOnline = false,
        StartAtUtc = startAtUtc,
        EndAtUtc = startAtUtc.AddHours(3),
        Capacity = capacity,
        TicketPrice = price,
        Currency = "USD",
        Status = status
    };
}
