using System.Net;
using System.Net.Http.Json;
using EventManagement.Application.DTOs.Attendance;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.DTOs.Registrations;
using EventManagement.Domain.Enums;
using EventManagement.Tests.TestInfrastructure;

namespace EventManagement.Tests;

public sealed class AttendanceApiTests
{
    [Fact]
    public async Task CheckIn_And_List_Enforce_Admin_Or_Owning_Organizer_Authorization()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var ownerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var otherOrganizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerBId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);
        using var guestClient = factory.CreateClientAs(null);

        var category = await CreateCategoryAsync(adminClient, "Attendance Auth");
        var ev = await CreateEventAsync(ownerClient, category.Id, "Owner Event", ticketPrice: 0m);
        var reg = await RegisterAsync(attendeeClient, ev.Id);

        var request = new CheckInAttendanceRequest
        {
            EventId = ev.Id,
            RegistrationId = reg.Id
        };

        // Guest -> 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PostAsJsonAsync("/api/attendance/check-in", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.GetAsync($"/api/events/{ev.Id}/attendance")).StatusCode);

        // Attendee -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await attendeeClient.PostAsJsonAsync("/api/attendance/check-in", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attendeeClient.GetAsync($"/api/events/{ev.Id}/attendance")).StatusCode);

        // Non-owning Organizer -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await otherOrganizerClient.PostAsJsonAsync("/api/attendance/check-in", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherOrganizerClient.GetAsync($"/api/events/{ev.Id}/attendance")).StatusCode);

        // Owning Organizer -> 201 Created on check-in and 200 OK on list
        var checkInResp = await ownerClient.PostAsJsonAsync("/api/attendance/check-in", request);
        Assert.Equal(HttpStatusCode.Created, checkInResp.StatusCode);

        var ownerListResp = await ownerClient.GetAsync($"/api/events/{ev.Id}/attendance");
        Assert.Equal(HttpStatusCode.OK, ownerListResp.StatusCode);

        // Admin -> 200 OK on list for any organizer's event
        var adminListResp = await adminClient.GetAsync($"/api/events/{ev.Id}/attendance");
        Assert.Equal(HttpStatusCode.OK, adminListResp.StatusCode);
    }

    [Fact]
    public async Task CheckIn_Records_Audit_Fields_Supports_TicketCode_And_Prevents_Duplicates()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var ownerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var category = await CreateCategoryAsync(adminClient, "CheckIn Flow");
        var ev = await CreateEventAsync(ownerClient, category.Id, "Summit 2026", ticketPrice: 0m);
        var reg = await RegisterAsync(attendeeClient, ev.Id);

        var before = DateTime.UtcNow.AddSeconds(-5);
        var checkInResp = await adminClient.PostAsJsonAsync("/api/attendance/check-in", new CheckInAttendanceRequest
        {
            EventId = ev.Id,
            TicketCode = reg.TicketCode,
            Notes = "Front desk check-in"
        });
        var after = DateTime.UtcNow.AddSeconds(5);

        Assert.Equal(HttpStatusCode.Created, checkInResp.StatusCode);
        var envelope = await checkInResp.Content.ReadFromJsonAsync<ApiResponse<AttendanceDto>>();
        Assert.True(envelope!.Success);
        Assert.NotNull(envelope.Data);
        Assert.Equal(reg.Id, envelope.Data!.RegistrationId);
        Assert.Equal(ev.Id, envelope.Data.EventId);
        Assert.Equal(factory.AttendeeId, envelope.Data.UserId);
        Assert.Equal(factory.AdminId, envelope.Data.CheckedInByUserId);
        Assert.Equal(AttendanceStatus.CheckedIn, envelope.Data.Status);
        Assert.Equal("Front desk check-in", envelope.Data.Notes);
        Assert.InRange(envelope.Data.CheckedInAtUtc, before, after);

        // Duplicate check-in -> 409 Conflict
        var duplicateResp = await ownerClient.PostAsJsonAsync("/api/attendance/check-in", new CheckInAttendanceRequest
        {
            EventId = ev.Id,
            RegistrationId = reg.Id
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateResp.StatusCode);
    }

    [Fact]
    public async Task CheckIn_Rejects_Wrong_Event_Cancelled_And_Pending_Registrations()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var ownerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);

        var category = await CreateCategoryAsync(adminClient, "Validation");
        var freeEventA = await CreateEventAsync(ownerClient, category.Id, "Free Event A", ticketPrice: 0m);
        var freeEventB = await CreateEventAsync(ownerClient, category.Id, "Free Event B", ticketPrice: 0m);
        var paidEvent = await CreateEventAsync(ownerClient, category.Id, "Paid Event", ticketPrice: 50m);

        var regA = await RegisterAsync(attendeeClient, freeEventA.Id);
        var pendingReg = await RegisterAsync(attendeeClient, paidEvent.Id);

        // Registration does not belong to freeEventB -> 400 BadRequest
        var wrongEventResp = await ownerClient.PostAsJsonAsync("/api/attendance/check-in", new CheckInAttendanceRequest
        {
            EventId = freeEventB.Id,
            RegistrationId = regA.Id
        });
        Assert.Equal(HttpStatusCode.BadRequest, wrongEventResp.StatusCode);

        // Pending (unpaid) registration -> 409 Conflict
        var pendingResp = await ownerClient.PostAsJsonAsync("/api/attendance/check-in", new CheckInAttendanceRequest
        {
            EventId = paidEvent.Id,
            RegistrationId = pendingReg.Id
        });
        Assert.Equal(HttpStatusCode.Conflict, pendingResp.StatusCode);

        // Cancelled registration -> 409 Conflict
        var cancelResp = await attendeeClient.PatchAsJsonAsync(
            $"/api/registrations/{regA.Id}/cancel",
            new CancelRegistrationRequest { Reason = "Cannot attend" });
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);

        var cancelledResp = await ownerClient.PostAsJsonAsync("/api/attendance/check-in", new CheckInAttendanceRequest
        {
            EventId = freeEventA.Id,
            RegistrationId = regA.Id
        });
        Assert.Equal(HttpStatusCode.Conflict, cancelledResp.StatusCode);
    }

    [Fact]
    public async Task GetEventAttendance_Returns_Paged_Filtered_Results()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var ownerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);
        using var otherOrgClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerBId);

        var category = await CreateCategoryAsync(adminClient, "Listing");
        var ev = await CreateEventAsync(ownerClient, category.Id, "Dev Conference", ticketPrice: 0m);

        var reg1 = await RegisterAsync(attendeeClient, ev.Id);
        var reg2 = await RegisterAsync(otherOrgClient, ev.Id);

        Assert.Equal(HttpStatusCode.Created, (await ownerClient.PostAsJsonAsync("/api/attendance/check-in", new CheckInAttendanceRequest
        {
            EventId = ev.Id,
            RegistrationId = reg1.Id
        })).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await ownerClient.PostAsJsonAsync("/api/attendance/check-in", new CheckInAttendanceRequest
        {
            EventId = ev.Id,
            RegistrationId = reg2.Id
        })).StatusCode);

        // Paginated request: Take=1 should still report TotalCount=2
        var pagedResp = await ownerClient.GetAsync($"/api/events/{ev.Id}/attendance?skip=0&take=1&sortBy=CheckedInAtUtc%20asc");
        Assert.Equal(HttpStatusCode.OK, pagedResp.StatusCode);
        var paged = (await pagedResp.Content.ReadFromJsonAsync<ApiResponse<PagedResultDto<AttendanceDto>>>())!.Data!;
        Assert.Equal(2, paged.TotalCount);
        Assert.Single(paged.Items);
        Assert.Equal("Attendee User", paged.Items[0].AttendeeFullName);

        // Search by ticket code
        var searchResp = await adminClient.GetAsync($"/api/events/{ev.Id}/attendance?search={Uri.EscapeDataString(reg2.TicketCode)}");
        Assert.Equal(HttpStatusCode.OK, searchResp.StatusCode);
        var searched = (await searchResp.Content.ReadFromJsonAsync<ApiResponse<PagedResultDto<AttendanceDto>>>())!.Data!;
        Assert.Equal(1, searched.TotalCount);
        Assert.Single(searched.Items);
        Assert.Equal(reg2.Id, searched.Items[0].RegistrationId);
    }

    [Fact]
    public async Task CheckOut_Enforces_Auth_Requires_Prior_CheckIn_Updates_Timestamp_And_Prevents_Duplicate_CheckOut()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var ownerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var otherOrganizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerBId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee, factory.AttendeeId);
        using var guestClient = factory.CreateClientAs(null);

        var category = await CreateCategoryAsync(adminClient, "CheckOut Flow");
        var ev = await CreateEventAsync(ownerClient, category.Id, "Summit CheckOut", ticketPrice: 0m);
        var reg = await RegisterAsync(attendeeClient, ev.Id);

        var checkOutReq = new CheckOutAttendanceRequest
        {
            EventId = ev.Id,
            RegistrationId = reg.Id,
            Notes = "Checked out at exit gate"
        };

        // Auth checks: Guest -> 401, Attendee -> 403, non-owning Organizer -> 403
        Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PostAsJsonAsync("/api/attendance/check-out", checkOutReq)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attendeeClient.PostAsJsonAsync("/api/attendance/check-out", checkOutReq)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherOrganizerClient.PostAsJsonAsync("/api/attendance/check-out", checkOutReq)).StatusCode);

        // Cannot check out before checking in -> 409 Conflict
        var beforeCheckInResp = await ownerClient.PostAsJsonAsync("/api/attendance/check-out", checkOutReq);
        Assert.Equal(HttpStatusCode.Conflict, beforeCheckInResp.StatusCode);

        // Check in first
        var checkInResp = await ownerClient.PostAsJsonAsync("/api/attendance/check-in", new CheckInAttendanceRequest
        {
            EventId = ev.Id,
            RegistrationId = reg.Id,
            Notes = "Initial check-in"
        });
        Assert.Equal(HttpStatusCode.Created, checkInResp.StatusCode);

        // Check out -> 200 OK
        var before = DateTime.UtcNow.AddSeconds(-5);
        var checkOutResp = await ownerClient.PostAsJsonAsync("/api/attendance/check-out", checkOutReq);
        var after = DateTime.UtcNow.AddSeconds(5);

        Assert.Equal(HttpStatusCode.OK, checkOutResp.StatusCode);
        var envelope = await checkOutResp.Content.ReadFromJsonAsync<ApiResponse<AttendanceDto>>();
        Assert.True(envelope!.Success);
        Assert.NotNull(envelope.Data);
        Assert.Equal(AttendanceStatus.CheckedOut, envelope.Data!.Status);
        Assert.NotNull(envelope.Data.CheckedOutAtUtc);
        Assert.InRange(envelope.Data.CheckedOutAtUtc!.Value, before, after);
        Assert.Equal("Checked out at exit gate", envelope.Data.Notes);

        // Duplicate check-out -> 409 Conflict
        var duplicateCheckOutResp = await adminClient.PostAsJsonAsync("/api/attendance/check-out", checkOutReq);
        Assert.Equal(HttpStatusCode.Conflict, duplicateCheckOutResp.StatusCode);

        // Filter attendance list by Status=CheckedOut
        var filteredResp = await ownerClient.GetAsync($"/api/events/{ev.Id}/attendance?status={(int)AttendanceStatus.CheckedOut}");
        Assert.Equal(HttpStatusCode.OK, filteredResp.StatusCode);
        var filtered = (await filteredResp.Content.ReadFromJsonAsync<ApiResponse<PagedResultDto<AttendanceDto>>>())!.Data!;
        Assert.Equal(1, filtered.TotalCount);
        Assert.Equal(AttendanceStatus.CheckedOut, filtered.Items[0].Status);
    }

    private static async Task<CategoryDto> CreateCategoryAsync(HttpClient adminClient, string name)
    {
        var resp = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest
        {
            Name = name,
            Description = $"{name} description"
        });
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<ApiResponse<CategoryDto>>())!.Data!;
    }

    private static async Task<EventDetailsDto> CreateEventAsync(
        HttpClient managerClient,
        Guid categoryId,
        string title,
        decimal ticketPrice)
    {
        var start = DateTime.UtcNow.AddDays(5);
        var resp = await managerClient.PostAsJsonAsync("/api/events", new CreateEventRequest
        {
            Title = title,
            Description = $"{title} details",
            VenueName = "Main Hall",
            City = "Austin",
            IsOnline = false,
            StartAtUtc = start,
            EndAtUtc = start.AddHours(3),
            Capacity = 100,
            TicketPrice = ticketPrice,
            Currency = "USD",
            CategoryId = categoryId
        });
        resp.EnsureSuccessStatusCode();
        var created = (await resp.Content.ReadFromJsonAsync<ApiResponse<EventDetailsDto>>())!.Data!;

        var publishResp = await managerClient.PatchAsJsonAsync(
            $"/api/events/{created.Id}/status",
            new UpdateEventStatusRequest { Status = EventStatus.Published });
        publishResp.EnsureSuccessStatusCode();
        return (await publishResp.Content.ReadFromJsonAsync<ApiResponse<EventDetailsDto>>())!.Data!;
    }

    private static async Task<RegistrationDto> RegisterAsync(HttpClient client, Guid eventId)
    {
        var resp = await client.PostAsJsonAsync("/api/registrations", new CreateRegistrationRequest
        {
            EventId = eventId
        });
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<ApiResponse<RegistrationDto>>())!.Data!;
    }
}
