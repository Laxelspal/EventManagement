using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Domain.Enums;
using EventManagement.Tests.TestInfrastructure;

namespace EventManagement.Tests;

public sealed class EventsApiTests
{
    [Fact]
    public async Task Create_Takes_OrganizerId_From_Claims_And_Returns_Category_And_Organizer_Details()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);

        var category = await CreateCategoryAsync(adminClient, "Conferences");

        // Send a spoofed organizerId in JSON body to verify server ignores it and uses authenticated claim
        var payload = new
        {
            categoryId = category.Id,
            organizerId = factory.OrganizerBId,
            title = "DotNet Summit 2027",
            description = "Annual .NET engineering conference",
            venueName = "Convention Center",
            city = "Seattle",
            isOnline = false,
            startAtUtc = DateTime.UtcNow.AddDays(10),
            endAtUtc = DateTime.UtcNow.AddDays(10).AddHours(6),
            registrationStartAtUtc = DateTime.UtcNow.AddDays(1),
            registrationEndAtUtc = DateTime.UtcNow.AddDays(9),
            capacity = 200,
            ticketPrice = 149.99m,
            currency = "USD",
            status = EventStatus.Published
        };

        var createResp = await organizerClient.PostAsync(
            "/api/events",
            new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var details = await createResp.Content.ReadFromJsonAsync<EventDetailsDto>();
        Assert.NotNull(details);
        Assert.Equal(category.Id, details!.Category.Id);
        Assert.Equal("Conferences", details.Category.Name);
        Assert.Equal(factory.OrganizerAId, details.Organizer.Id);
        Assert.Equal("Organizer Alpha", details.Organizer.FullName);
        Assert.Equal("org-a@test.local", details.Organizer.Email);
    }

    [Fact]
    public async Task Role_Visibility_Restricts_Drafts_And_Enforces_Ownership()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var orgAClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var orgBClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerBId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee);
        using var guestClient = factory.CreateClientAs(null);

        var category = await CreateCategoryAsync(adminClient, "Meetups");

        var draftEvent = await CreateEventAsync(orgAClient, category.Id, "Org A Draft", EventStatus.Draft, daysFromNow: 7);
        var publishedEvent = await CreateEventAsync(orgAClient, category.Id, "Org A Published", EventStatus.Published, daysFromNow: 8);

        // Guest & Attendee see only Published events
        var guestList = await guestClient.GetFromJsonAsync<PagedResult<EventListItemDto>>("/api/events");
        Assert.Single(guestList!.Items);
        Assert.Equal(publishedEvent.Id, guestList.Items[0].Id);
        Assert.Equal(HttpStatusCode.NotFound, (await guestClient.GetAsync($"/api/events/{draftEvent.Id}")).StatusCode);

        var attendeeList = await attendeeClient.GetFromJsonAsync<PagedResult<EventListItemDto>>("/api/events");
        Assert.Single(attendeeList!.Items);
        Assert.Equal(HttpStatusCode.NotFound, (await attendeeClient.GetAsync($"/api/events/{draftEvent.Id}")).StatusCode);

        // Organizer A sees own Draft + Published; Organizer B sees only Published
        var orgAList = await orgAClient.GetFromJsonAsync<PagedResult<EventListItemDto>>("/api/events");
        Assert.Equal(2, orgAList!.TotalCount);

        var orgBList = await orgBClient.GetFromJsonAsync<PagedResult<EventListItemDto>>("/api/events");
        Assert.Single(orgBList!.Items);
        Assert.Equal(HttpStatusCode.NotFound, (await orgBClient.GetAsync($"/api/events/{draftEvent.Id}")).StatusCode);

        // Attendee & Guest cannot create/update/cancel/delete
        Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PostAsJsonAsync("/api/events", BuildValidRequest(category.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attendeeClient.PostAsJsonAsync("/api/events", BuildValidRequest(category.Id))).StatusCode);

        // Organizer B cannot update, cancel, or delete Organizer A's event
        var updatePayload = BuildUpdateRequest(category.Id, "Tampered Title");
        Assert.Equal(HttpStatusCode.Forbidden, (await orgBClient.PutAsJsonAsync($"/api/events/{publishedEvent.Id}", updatePayload)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await orgBClient.PatchAsync($"/api/events/{publishedEvent.Id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await orgBClient.DeleteAsync($"/api/events/{publishedEvent.Id}")).StatusCode);

        // Admin can view and manage any organizer's event
        var adminList = await adminClient.GetFromJsonAsync<PagedResult<EventListItemDto>>("/api/events");
        Assert.Equal(2, adminList!.TotalCount);
        var adminUpdate = await adminClient.PutAsJsonAsync($"/api/events/{draftEvent.Id}", BuildUpdateRequest(category.Id, "Admin Updated Draft"));
        Assert.Equal(HttpStatusCode.OK, adminUpdate.StatusCode);
    }

    [Fact]
    public async Task Create_Validates_Title_Dates_RegistrationWindow_Capacity_Price_And_ActiveCategory()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);

        var activeCat = await CreateCategoryAsync(adminClient, "Active Cat");
        var inactiveCat = await CreateCategoryAsync(adminClient, "Inactive Cat");
        await adminClient.PatchAsync($"/api/categories/{inactiveCat.Id}/deactivate", null);

        // Blank title
        var blankTitle = BuildValidRequest(activeCat.Id);
        blankTitle.Title = "   ";
        Assert.Equal(HttpStatusCode.BadRequest, (await organizerClient.PostAsJsonAsync("/api/events", blankTitle)).StatusCode);

        // EndAtUtc <= StartAtUtc
        var badDates = BuildValidRequest(activeCat.Id);
        badDates.EndAtUtc = badDates.StartAtUtc;
        Assert.Equal(HttpStatusCode.BadRequest, (await organizerClient.PostAsJsonAsync("/api/events", badDates)).StatusCode);

        // Registration window ends after event start
        var badRegWindow = BuildValidRequest(activeCat.Id);
        badRegWindow.RegistrationStartAtUtc = DateTime.UtcNow.AddDays(1);
        badRegWindow.RegistrationEndAtUtc = badRegWindow.StartAtUtc.AddHours(1);
        Assert.Equal(HttpStatusCode.BadRequest, (await organizerClient.PostAsJsonAsync("/api/events", badRegWindow)).StatusCode);

        // Capacity <= 0
        var badCapacity = BuildValidRequest(activeCat.Id);
        badCapacity.Capacity = 0;
        Assert.Equal(HttpStatusCode.BadRequest, (await organizerClient.PostAsJsonAsync("/api/events", badCapacity)).StatusCode);

        // Negative price
        var badPrice = BuildValidRequest(activeCat.Id);
        badPrice.TicketPrice = -5m;
        Assert.Equal(HttpStatusCode.BadRequest, (await organizerClient.PostAsJsonAsync("/api/events", badPrice)).StatusCode);

        // Inactive category
        var inactiveCatReq = BuildValidRequest(inactiveCat.Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await organizerClient.PostAsJsonAsync("/api/events", inactiveCatReq)).StatusCode);
    }

    [Fact]
    public async Task Delete_Is_Blocked_When_Registrations_Exist_And_Cancel_Or_SoftDelete_Works()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);

        var category = await CreateCategoryAsync(adminClient, "Seminars");
        var eventWithReg = await CreateEventAsync(organizerClient, category.Id, "Event With Reg", EventStatus.Published, 10);
        var eventWithoutReg = await CreateEventAsync(organizerClient, category.Id, "Event Without Reg", EventStatus.Published, 12);

        await factory.SeedRegistrationAsync(eventWithReg.Id, factory.AttendeeId);

        // Cannot delete when registrations exist
        var blockedDelete = await organizerClient.DeleteAsync($"/api/events/{eventWithReg.Id}");
        Assert.Equal(HttpStatusCode.Conflict, blockedDelete.StatusCode);

        // Cancel succeeds instead
        var cancelResp = await organizerClient.PatchAsync($"/api/events/{eventWithReg.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.NoContent, cancelResp.StatusCode);
        var cancelledDetails = await organizerClient.GetFromJsonAsync<EventDetailsDto>($"/api/events/{eventWithReg.Id}");
        Assert.Equal(EventStatus.Cancelled, cancelledDetails!.Status);

        // Soft delete succeeds when no registrations exist
        var deleteResp = await organizerClient.DeleteAsync($"/api/events/{eventWithoutReg.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await organizerClient.GetAsync($"/api/events/{eventWithoutReg.Id}")).StatusCode);
    }

    [Fact]
    public async Task Search_Filters_Sorting_And_Pagination_Work_Correctly()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var guestClient = factory.CreateClientAs(null);

        var techCat = await CreateCategoryAsync(adminClient, "Tech");
        var artCat = await CreateCategoryAsync(adminClient, "Art");

        await CreateEventAsync(adminClient, techCat.Id, "Cloud Summit A", EventStatus.Published, 5, city: "Austin", price: 50m);
        await CreateEventAsync(adminClient, techCat.Id, "Cloud Summit B", EventStatus.Published, 10, city: "Seattle", price: 150m);
        await CreateEventAsync(adminClient, techCat.Id, "Cloud Summit C", EventStatus.Published, 15, city: "Seattle", price: 100m);
        await CreateEventAsync(adminClient, artCat.Id, "Design Expo", EventStatus.Published, 20, city: "Seattle", price: 25m);

        // Search + category + location + date filter + price desc sort + pagination
        var from = Uri.EscapeDataString(DateTime.UtcNow.AddDays(6).ToString("O"));
        var to = Uri.EscapeDataString(DateTime.UtcNow.AddDays(18).ToString("O"));
        var url = $"/api/events?search=Cloud&categoryId={techCat.Id}&location=Seattle&fromDateUtc={from}&toDateUtc={to}&sortBy=price&sortDirection=desc&pageNumber=1&pageSize=1";

        var page1 = await guestClient.GetFromJsonAsync<PagedResult<EventListItemDto>>(url);
        Assert.NotNull(page1);
        Assert.Equal(2, page1!.TotalCount);
        Assert.Equal(2, page1.TotalPages);
        Assert.True(page1.HasNextPage);
        Assert.False(page1.HasPreviousPage);
        Assert.Single(page1.Items);
        Assert.Equal("Cloud Summit B", page1.Items[0].Title);
        Assert.Equal(150m, page1.Items[0].TicketPrice);

        var page2Url = $"/api/events?search=Cloud&categoryId={techCat.Id}&location=Seattle&fromDateUtc={from}&toDateUtc={to}&sortBy=price&sortDirection=desc&pageNumber=2&pageSize=1";
        var page2 = await guestClient.GetFromJsonAsync<PagedResult<EventListItemDto>>(page2Url);
        Assert.Single(page2!.Items);
        Assert.Equal("Cloud Summit C", page2.Items[0].Title);
        Assert.True(page2.HasPreviousPage);
        Assert.False(page2.HasNextPage);
    }

    private static async Task<CategoryDto> CreateCategoryAsync(HttpClient client, string name)
    {
        var resp = await client.PostAsJsonAsync("/api/categories", new CreateCategoryRequest { Name = name });
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<CategoryDto>())!;
    }

    private static async Task<EventDetailsDto> CreateEventAsync(
        HttpClient client,
        Guid categoryId,
        string title,
        EventStatus status,
        int daysFromNow,
        string city = "Austin",
        decimal price = 50m)
    {
        var request = BuildValidRequest(categoryId);
        request.Title = title;
        request.City = city;
        request.TicketPrice = price;
        request.Status = status;
        request.StartAtUtc = DateTime.UtcNow.AddDays(daysFromNow);
        request.EndAtUtc = request.StartAtUtc.AddHours(4);
        request.RegistrationStartAtUtc = DateTime.UtcNow.AddHours(1);
        request.RegistrationEndAtUtc = request.StartAtUtc.AddHours(-1);

        var resp = await client.PostAsJsonAsync("/api/events", request);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<EventDetailsDto>())!;
    }

    private static CreateEventRequest BuildValidRequest(Guid categoryId)
    {
        var start = DateTime.UtcNow.AddDays(5);
        return new CreateEventRequest
        {
            CategoryId = categoryId,
            Title = "Sample Event",
            Description = "Sample event description",
            VenueName = "Main Auditorium",
            City = "Austin",
            IsOnline = false,
            StartAtUtc = start,
            EndAtUtc = start.AddHours(3),
            RegistrationStartAtUtc = DateTime.UtcNow.AddHours(1),
            RegistrationEndAtUtc = start.AddHours(-1),
            Capacity = 100,
            TicketPrice = 25m,
            Currency = "USD",
            Status = EventStatus.Published
        };
    }

    private static UpdateEventRequest BuildUpdateRequest(Guid categoryId, string title)
    {
        var start = DateTime.UtcNow.AddDays(6);
        return new UpdateEventRequest
        {
            CategoryId = categoryId,
            Title = title,
            Description = "Updated description",
            VenueName = "Main Auditorium",
            City = "Austin",
            IsOnline = false,
            StartAtUtc = start,
            EndAtUtc = start.AddHours(3),
            RegistrationStartAtUtc = DateTime.UtcNow.AddHours(1),
            RegistrationEndAtUtc = start.AddHours(-1),
            Capacity = 120,
            TicketPrice = 30m,
            Currency = "USD",
            Status = EventStatus.Published
        };
    }
}
