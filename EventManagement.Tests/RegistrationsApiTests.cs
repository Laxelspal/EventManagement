using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.DTOs.Payments;
using EventManagement.Application.DTOs.Registrations;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EventManagement.Tests;

public sealed class RegistrationsApiTests
{
    [Fact]
    public async Task Create_Requires_Auth_Uses_Claim_UserId_And_Generates_Unique_TicketCode()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);
        using var guestClient = factory.CreateClientAs(null);

        var category = await CreateCategoryAsync(adminClient, "Tech");
        var ev = await CreateEventAsync(organizerClient, category.Id, "Cloud Summit", capacity: 10);

        // Unauthenticated -> 401
        var unauthResp = await guestClient.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = ev.Id });
        Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);

        // Spoofed userId in body must be ignored; UserId comes from claims
        var spoofedPayload = new { eventId = ev.Id, userId = factory.OrganizerBId };
        var createResp = await attendeeClient.PostAsync(
            "/api/registrations",
            new StringContent(JsonSerializer.Serialize(spoofedPayload), Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var envelope = await createResp.Content.ReadFromJsonAsync<ApiResponse<RegistrationDto>>();
        Assert.True(envelope!.Success);
        Assert.NotNull(envelope.Data);
        Assert.Equal(ev.Id, envelope.Data!.EventId);
        Assert.Equal(factory.AttendeeId, envelope.Data.UserId);
        Assert.Equal(RegistrationStatus.Pending, envelope.Data.Status);
        Assert.False(string.IsNullOrWhiteSpace(envelope.Data.TicketCode));
        Assert.Equal(ev.TicketPrice, envelope.Data.UnitPrice);
    }

    [Fact]
    public async Task Duplicate_Active_Registration_Returns_Conflict_And_Allows_ReRegistration_After_Cancel()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var category = await CreateCategoryAsync(adminClient, "Workshops");
        var ev = await CreateEventAsync(organizerClient, category.Id, "C# Workshop", capacity: 5);

        var firstResp = await attendeeClient.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = ev.Id });
        Assert.Equal(HttpStatusCode.Created, firstResp.StatusCode);
        var first = (await firstResp.Content.ReadFromJsonAsync<ApiResponse<RegistrationDto>>())!.Data!;

        // Duplicate active registration -> 409 Conflict
        var duplicateResp = await attendeeClient.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = ev.Id });
        Assert.Equal(HttpStatusCode.Conflict, duplicateResp.StatusCode);

        // Cancel first registration, then re-register -> 201 Created with new TicketCode
        var cancelResp = await attendeeClient.PatchAsJsonAsync(
            $"/api/registrations/{first.Id}/cancel",
            new CancelRegistrationRequest { Reason = "Schedule change" });
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);

        var reRegisterResp = await attendeeClient.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = ev.Id });
        Assert.Equal(HttpStatusCode.Created, reRegisterResp.StatusCode);
        var second = (await reRegisterResp.Content.ReadFromJsonAsync<ApiResponse<RegistrationDto>>())!.Data!;
        Assert.NotEqual(first.TicketCode, second.TicketCode);
    }

    [Fact]
    public async Task Capacity_Reached_Rejects_New_Registrations_Until_A_Seat_Is_Cancelled()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendee1Client = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var attendee2Id = await SeedAttendeeAsync(factory, "Attendee Two", "att2@test.local");
        using var attendee2Client = factory.CreateClientAs(UserRole.Attendee, attendee2Id);

        var category = await CreateCategoryAsync(adminClient, "Small");
        var ev = await CreateEventAsync(organizerClient, category.Id, "VIP Roundtable", capacity: 1);

        var reg1Resp = await attendee1Client.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = ev.Id });
        Assert.Equal(HttpStatusCode.Created, reg1Resp.StatusCode);
        var reg1 = (await reg1Resp.Content.ReadFromJsonAsync<ApiResponse<RegistrationDto>>())!.Data!;

        // Capacity reached -> 409 Conflict
        var reg2Resp = await attendee2Client.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = ev.Id });
        Assert.Equal(HttpStatusCode.Conflict, reg2Resp.StatusCode);

        // After attendee 1 cancels, attendee 2 can register
        var cancelResp = await attendee1Client.PatchAsJsonAsync($"/api/registrations/{reg1.Id}/cancel", new CancelRegistrationRequest { Reason = "Cannot attend" });
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);

        var reg2RetryResp = await attendee2Client.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = ev.Id });
        Assert.Equal(HttpStatusCode.Created, reg2RetryResp.StatusCode);
    }

    [Fact]
    public async Task Registration_Window_And_Event_Status_Are_Enforced()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var category = await CreateCategoryAsync(adminClient, "Windows");
        var now = DateTime.UtcNow;

        // Window not yet started
        var futureWindowEvent = await CreateEventAsync(
            organizerClient,
            category.Id,
            "Future Window",
            capacity: 10,
            regStart: now.AddDays(2),
            regEnd: now.AddDays(5));
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await attendeeClient.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = futureWindowEvent.Id })).StatusCode);

        // Window already closed
        var closedWindowEvent = await CreateEventAsync(
            organizerClient,
            category.Id,
            "Closed Window",
            capacity: 10,
            regStart: now.AddDays(-5),
            regEnd: now.AddMinutes(-5));
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await attendeeClient.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = closedWindowEvent.Id })).StatusCode);

        // Draft event
        var draftEvent = await CreateEventAsync(organizerClient, category.Id, "Draft Event", capacity: 10, status: EventStatus.Draft);
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await attendeeClient.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = draftEvent.Id })).StatusCode);

        // Cancelled event
        var cancelledEvent = await CreateEventAsync(organizerClient, category.Id, "Cancelled Event", capacity: 10, status: EventStatus.Published);
        Assert.Equal(HttpStatusCode.OK, (await organizerClient.PatchAsync($"/api/events/{cancelledEvent.Id}/cancel", null)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await attendeeClient.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = cancelledEvent.Id })).StatusCode);
    }

    [Fact]
    public async Task Cancel_Preserves_Record_Stores_Reason_And_Timestamp_And_Allows_Owner_Or_Admin()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendee1Client = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var attendee2Id = await SeedAttendeeAsync(factory, "Attendee Two", "att-cancel@test.local");
        using var attendee2Client = factory.CreateClientAs(UserRole.Attendee, attendee2Id);

        var category = await CreateCategoryAsync(adminClient, "Cancel");
        var ev = await CreateEventAsync(organizerClient, category.Id, "Cancelable Event", capacity: 10);

        var reg1 = (await (await attendee1Client.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = ev.Id }))
            .Content.ReadFromJsonAsync<ApiResponse<RegistrationDto>>())!.Data!;
        var reg2 = (await (await attendee2Client.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = ev.Id }))
            .Content.ReadFromJsonAsync<ApiResponse<RegistrationDto>>())!.Data!;

        // Owner cancels with reason
        var ownerCancelResp = await attendee1Client.PatchAsJsonAsync(
            $"/api/registrations/{reg1.Id}/cancel",
            new CancelRegistrationRequest { Reason = "Travel conflict" });
        Assert.Equal(HttpStatusCode.OK, ownerCancelResp.StatusCode);
        var cancelled1 = (await ownerCancelResp.Content.ReadFromJsonAsync<ApiResponse<RegistrationDto>>())!.Data!;
        Assert.Equal(RegistrationStatus.Cancelled, cancelled1.Status);
        Assert.Equal("Travel conflict", cancelled1.CancellationReason);
        Assert.NotNull(cancelled1.CancelledAtUtc);

        // Repeat cancel -> 409 Conflict
        var repeatCancelResp = await attendee1Client.PatchAsJsonAsync(
            $"/api/registrations/{reg1.Id}/cancel",
            new CancelRegistrationRequest { Reason = "Again" });
        Assert.Equal(HttpStatusCode.Conflict, repeatCancelResp.StatusCode);

        // Admin cancels another user's registration
        var adminCancelResp = await adminClient.PatchAsJsonAsync(
            $"/api/registrations/{reg2.Id}/cancel",
            new CancelRegistrationRequest { Reason = "Admin override" });
        Assert.Equal(HttpStatusCode.OK, adminCancelResp.StatusCode);

        // Verify record is preserved (not soft-deleted) in DB
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var persisted = await db.Registrations.SingleOrDefaultAsync(r => r.Id == reg1.Id);
        Assert.NotNull(persisted);
        Assert.False(persisted!.IsDeleted);
        Assert.Equal(RegistrationStatus.Cancelled, persisted.Status);
    }

    [Fact]
    public async Task Attendee_Cannot_Access_Or_Cancel_Another_Attendees_Registrations()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendee1Client = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var attendee2Id = await SeedAttendeeAsync(factory, "Other Attendee", "other-att@test.local");
        using var attendee2Client = factory.CreateClientAs(UserRole.Attendee, attendee2Id);

        var category = await CreateCategoryAsync(adminClient, "Isolation");
        var ev1 = await CreateEventAsync(organizerClient, category.Id, "Event One", capacity: 10);
        var ev2 = await CreateEventAsync(organizerClient, category.Id, "Event Two", capacity: 10);

        var reg1 = (await (await attendee1Client.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = ev1.Id }))
            .Content.ReadFromJsonAsync<ApiResponse<RegistrationDto>>())!.Data!;
        await attendee1Client.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = ev2.Id });

        // Attendee 2 cannot cancel Attendee 1's registration -> 403 Forbidden
        var forbiddenCancel = await attendee2Client.PatchAsJsonAsync(
            $"/api/registrations/{reg1.Id}/cancel",
            new CancelRegistrationRequest { Reason = "Hijack" });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCancel.StatusCode);

        // Attendee 2's /my history is empty (does not leak Attendee 1's registrations)
        var attendee2History = (await attendee2Client.GetFromJsonAsync<ApiResponse<PagedResultDto<RegistrationDto>>>("/api/registrations/my"))!.Data!;
        Assert.Equal(0, attendee2History.TotalCount);
        Assert.Empty(attendee2History.Items);

        // Attendee 1's /my supports pagination & filtering
        var attendee1Page = (await attendee1Client.GetFromJsonAsync<ApiResponse<PagedResultDto<RegistrationDto>>>(
            $"/api/registrations/my?status={(int)RegistrationStatus.Pending}&take=1&skip=0"))!.Data!;
        Assert.Equal(2, attendee1Page.TotalCount);
        Assert.Single(attendee1Page.Items);
        Assert.All(attendee1Page.Items, item => Assert.Equal(factory.AttendeeId, item.UserId));
    }

    [Fact]
    public async Task Event_Registrations_Endpoint_Enforces_Admin_Or_Owning_Organizer()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerAClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var organizerBClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerBId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var category = await CreateCategoryAsync(adminClient, "OrganizerAuth");
        var orgAEvent = await CreateEventAsync(organizerAClient, category.Id, "Org A Event", capacity: 10);
        await attendeeClient.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = orgAEvent.Id });

        // Attendee -> 403 Forbidden
        Assert.Equal(HttpStatusCode.Forbidden, (await attendeeClient.GetAsync($"/api/events/{orgAEvent.Id}/registrations")).StatusCode);

        // Non-owning Organizer B -> 403 Forbidden
        Assert.Equal(HttpStatusCode.Forbidden, (await organizerBClient.GetAsync($"/api/events/{orgAEvent.Id}/registrations")).StatusCode);

        // Owning Organizer A -> 200 OK with paginated list
        var orgAResp = await organizerAClient.GetFromJsonAsync<ApiResponse<PagedResultDto<RegistrationDto>>>($"/api/events/{orgAEvent.Id}/registrations");
        Assert.True(orgAResp!.Success);
        Assert.Equal(1, orgAResp.Data!.TotalCount);
        Assert.Single(orgAResp.Data.Items);

        // Admin -> 200 OK with paginated list
        var adminResp = await adminClient.GetFromJsonAsync<ApiResponse<PagedResultDto<RegistrationDto>>>($"/api/events/{orgAEvent.Id}/registrations");
        Assert.True(adminResp!.Success);
        Assert.Equal(1, adminResp.Data!.TotalCount);
    }

    [Fact]
    public async Task Concurrent_Registrations_Never_Exceed_Event_Capacity()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);

        var category = await CreateCategoryAsync(adminClient, "Concurrency");
        const int capacity = 3;
        const int totalAttendees = 10;
        var ev = await CreateEventAsync(organizerClient, category.Id, "Hot Ticket Event", capacity: capacity);

        var clients = new List<HttpClient>(totalAttendees);
        for (var i = 0; i < totalAttendees; i++)
        {
            var attendeeId = await SeedAttendeeAsync(factory, $"Concurrent User {i}", $"concurrent-{i}@test.local");
            clients.Add(factory.CreateClientAs(UserRole.Attendee, attendeeId));
        }

        try
        {
            var tasks = clients.Select(c =>
                c.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest { EventId = ev.Id }));
            var responses = await Task.WhenAll(tasks);

            var createdCount = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
            var conflictCount = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);

            Assert.Equal(capacity, createdCount);
            Assert.Equal(totalAttendees - capacity, conflictCount);

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var persistedActive = await db.Registrations.CountAsync(
                r => r.EventId == ev.Id && r.Status != RegistrationStatus.Cancelled);
            Assert.Equal(capacity, persistedActive);
        }
        finally
        {
            foreach (var client in clients)
            {
                client.Dispose();
            }
        }
    }

    [Fact]
    public async Task EventDetails_Reflects_Capacity_And_User_Registration_Lifecycle_For_Free_And_Paid_Events()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendee1Client = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);
        var attendee2Id = await SeedAttendeeAsync(factory, "Second Attendee", "second-att@test.local");
        using var attendee2Client = factory.CreateClientAs(UserRole.Attendee, attendee2Id);
        using var guestClient = factory.CreateClientAs(null);

        var category = await CreateCategoryAsync(adminClient, "Community");

        // 1. Free Event -> immediately Confirmed
        var freeEvent = await CreateEventAsync(
            organizerClient,
            category.Id,
            "Free Community Meetup",
            capacity: 2,
            ticketPrice: 0m);

        var initialDetails = (await attendee1Client.GetFromJsonAsync<ApiResponse<EventDetailsDto>>($"/api/events/{freeEvent.Id}"))!.Data!;
        Assert.Equal(0, initialDetails.RegisteredCount);
        Assert.Equal(2, initialDetails.RemainingCapacity);
        Assert.False(initialDetails.IsCurrentUserRegistered);
        Assert.Null(initialDetails.CurrentUserRegistration);

        var freeRegResp = await attendee1Client.PostAsJsonAsync(
            "/api/registrations",
            new CreateRegistrationRequest { EventId = freeEvent.Id });
        Assert.Equal(HttpStatusCode.Created, freeRegResp.StatusCode);
        var freeReg = (await freeRegResp.Content.ReadFromJsonAsync<ApiResponse<RegistrationDto>>())!.Data!;
        Assert.Equal(RegistrationStatus.Confirmed, freeReg.Status);

        var attendee1FreeDetails = (await attendee1Client.GetFromJsonAsync<ApiResponse<EventDetailsDto>>($"/api/events/{freeEvent.Id}"))!.Data!;
        Assert.Equal(1, attendee1FreeDetails.RegisteredCount);
        Assert.Equal(1, attendee1FreeDetails.RemainingCapacity);
        Assert.True(attendee1FreeDetails.IsCurrentUserRegistered);
        Assert.NotNull(attendee1FreeDetails.CurrentUserRegistration);
        Assert.Equal(freeReg.Id, attendee1FreeDetails.CurrentUserRegistration!.Id);
        Assert.Equal(freeReg.TicketCode, attendee1FreeDetails.CurrentUserRegistration.TicketCode);
        Assert.Equal(RegistrationStatus.Confirmed, attendee1FreeDetails.CurrentUserRegistration.Status);

        // Guest and other attendee see updated capacity without user registration data
        var guestFreeDetails = (await guestClient.GetFromJsonAsync<ApiResponse<EventDetailsDto>>($"/api/events/{freeEvent.Id}"))!.Data!;
        Assert.Equal(1, guestFreeDetails.RegisteredCount);
        Assert.Equal(1, guestFreeDetails.RemainingCapacity);
        Assert.False(guestFreeDetails.IsCurrentUserRegistered);
        Assert.Null(guestFreeDetails.CurrentUserRegistration);

        var attendee2FreeDetails = (await attendee2Client.GetFromJsonAsync<ApiResponse<EventDetailsDto>>($"/api/events/{freeEvent.Id}"))!.Data!;
        Assert.False(attendee2FreeDetails.IsCurrentUserRegistered);
        Assert.Null(attendee2FreeDetails.CurrentUserRegistration);

        // 2. Paid Event -> Pending -> Failed Payment (still Pending) -> Succeeded Payment (Confirmed) -> Cancel (Reset)
        var paidEvent = await CreateEventAsync(
            organizerClient,
            category.Id,
            "Paid Bootcamp",
            capacity: 1,
            ticketPrice: 75m);

        var paidRegResp = await attendee1Client.PostAsJsonAsync(
            "/api/registrations",
            new CreateRegistrationRequest { EventId = paidEvent.Id });
        Assert.Equal(HttpStatusCode.Created, paidRegResp.StatusCode);
        var paidReg = (await paidRegResp.Content.ReadFromJsonAsync<ApiResponse<RegistrationDto>>())!.Data!;
        Assert.Equal(RegistrationStatus.Pending, paidReg.Status);

        var pendingDetails = (await attendee1Client.GetFromJsonAsync<ApiResponse<EventDetailsDto>>($"/api/events/{paidEvent.Id}"))!.Data!;
        Assert.Equal(1, pendingDetails.RegisteredCount);
        Assert.Equal(0, pendingDetails.RemainingCapacity);
        Assert.True(pendingDetails.IsCurrentUserRegistered);
        Assert.Equal(RegistrationStatus.Pending, pendingDetails.CurrentUserRegistration!.Status);

        var failPayResp = await attendee1Client.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = paidReg.Id,
            Method = PaymentMethod.Card,
            Outcome = SimulatedPaymentOutcome.Fail,
            FailureReason = "Card declined",
            IdempotencyKey = "idem-fail-1"
        });
        Assert.Equal(HttpStatusCode.Created, failPayResp.StatusCode);

        var afterFailDetails = (await attendee1Client.GetFromJsonAsync<ApiResponse<EventDetailsDto>>($"/api/events/{paidEvent.Id}"))!.Data!;
        Assert.Equal(RegistrationStatus.Pending, afterFailDetails.CurrentUserRegistration!.Status);

        var succeedPayResp = await attendee1Client.PostAsJsonAsync("/api/payments/simulate", new SimulatePaymentRequest
        {
            RegistrationId = paidReg.Id,
            Method = PaymentMethod.Card,
            Outcome = SimulatedPaymentOutcome.Succeed,
            IdempotencyKey = "idem-ok-1"
        });
        Assert.Equal(HttpStatusCode.Created, succeedPayResp.StatusCode);

        var confirmedDetails = (await attendee1Client.GetFromJsonAsync<ApiResponse<EventDetailsDto>>($"/api/events/{paidEvent.Id}"))!.Data!;
        Assert.True(confirmedDetails.IsCurrentUserRegistered);
        Assert.Equal(RegistrationStatus.Confirmed, confirmedDetails.CurrentUserRegistration!.Status);

        var cancelResp = await attendee1Client.PatchAsJsonAsync(
            $"/api/registrations/{paidReg.Id}/cancel",
            new CancelRegistrationRequest { Reason = "Plan changed" });
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);

        var afterCancelDetails = (await attendee1Client.GetFromJsonAsync<ApiResponse<EventDetailsDto>>($"/api/events/{paidEvent.Id}"))!.Data!;
        Assert.Equal(0, afterCancelDetails.RegisteredCount);
        Assert.Equal(1, afterCancelDetails.RemainingCapacity);
        Assert.False(afterCancelDetails.IsCurrentUserRegistered);
        Assert.Null(afterCancelDetails.CurrentUserRegistration);
    }

    private static async Task<CategoryDto> CreateCategoryAsync(HttpClient adminClient, string name)
    {
        var resp = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest
        {
            Name = name,
            Description = $"{name} category"
        });
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<ApiResponse<CategoryDto>>())!.Data!;
    }

    private static async Task<EventDetailsDto> CreateEventAsync(
        HttpClient organizerClient,
        Guid categoryId,
        string title,
        int capacity,
        EventStatus status = EventStatus.Published,
        DateTime? regStart = null,
        DateTime? regEnd = null,
        decimal ticketPrice = 50m)
    {
        var start = DateTime.UtcNow.AddDays(10);
        var resp = await organizerClient.PostAsJsonAsync("/api/events", new CreateEventRequest
        {
            CategoryId = categoryId,
            Title = title,
            Description = $"{title} description",
            VenueName = "Main Hall",
            City = "Austin",
            IsOnline = false,
            StartAtUtc = start,
            EndAtUtc = start.AddHours(4),
            RegistrationStartAtUtc = regStart,
            RegistrationEndAtUtc = regEnd,
            Capacity = capacity,
            TicketPrice = ticketPrice,
            Currency = "USD",
            Status = status
        });
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<ApiResponse<EventDetailsDto>>())!.Data!;
    }

    private static async Task<Guid> SeedAttendeeAsync(CustomWebApplicationFactory factory, string fullName, string email)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new User { FullName = fullName, Email = email, Role = UserRole.Attendee };
        db.DomainUsers.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }
}
