using System.Net;
using System.Net.Http.Headers;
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
        var createEnvelope = await createResp.Content.ReadFromJsonAsync<ApiResponse<EventDetailsDto>>();
        Assert.True(createEnvelope!.Success);
        Assert.Null(createEnvelope.Error);
        var details = createEnvelope.Data;
        Assert.NotNull(details);
        Assert.Equal(category.Id, details!.Category.Id);
        Assert.Equal("Conferences", details.Category.Name);
        Assert.Equal(factory.OrganizerAId, details.Organizer.Id);
        Assert.Equal("Organizer Alpha", details.Organizer.FullName);
        Assert.Equal("org-a@test.local", details.Organizer.Email);
    }

    [Fact]
    public async Task Write_Endpoints_Enforce_Role_Authorization()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee);
        using var guestClient = factory.CreateClientAs(null);

        var category = await CreateCategoryAsync(adminClient, "Meetups");
        var seededEvent = await CreateEventAsync(organizerClient, category.Id, "Seeded Event", EventStatus.Draft, daysFromNow: 7);

        // Anonymous -> 401 Unauthorized on all write endpoints
        Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PostAsJsonAsync("/api/events", BuildValidRequest(category.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PutAsJsonAsync($"/api/events/{seededEvent.Id}", BuildUpdateRequest(category.Id, "Nope"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PatchAsJsonAsync($"/api/events/{seededEvent.Id}/status", new UpdateEventStatusRequest { Status = EventStatus.Published })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PatchAsync($"/api/events/{seededEvent.Id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.DeleteAsync($"/api/events/{seededEvent.Id}")).StatusCode);

        // Attendee -> 403 Forbidden on all write endpoints
        Assert.Equal(HttpStatusCode.Forbidden, (await attendeeClient.PostAsJsonAsync("/api/events", BuildValidRequest(category.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attendeeClient.PutAsJsonAsync($"/api/events/{seededEvent.Id}", BuildUpdateRequest(category.Id, "Nope"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attendeeClient.PatchAsJsonAsync($"/api/events/{seededEvent.Id}/status", new UpdateEventStatusRequest { Status = EventStatus.Published })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attendeeClient.PatchAsync($"/api/events/{seededEvent.Id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attendeeClient.DeleteAsync($"/api/events/{seededEvent.Id}")).StatusCode);
    }

    [Fact]
    public async Task Read_Visibility_Restricts_Events_By_Role_And_Ownership()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerAClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var organizerBClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerBId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee);
        using var guestClient = factory.CreateClientAs(null);

        var category = await CreateCategoryAsync(adminClient, "Visibility");

        var orgADraft = await CreateEventAsync(organizerAClient, category.Id, "OrgA Draft", EventStatus.Draft, daysFromNow: 5);
        var orgAPublished = await CreateEventAsync(organizerAClient, category.Id, "OrgA Published", EventStatus.Published, daysFromNow: 6);
        var orgBDraft = await CreateEventAsync(organizerBClient, category.Id, "OrgB Draft", EventStatus.Draft, daysFromNow: 7);
        var orgBPublished = await CreateEventAsync(organizerBClient, category.Id, "OrgB Published", EventStatus.Published, daysFromNow: 8);

        // Guest & Attendee see only Published events
        foreach (var client in new[] { guestClient, attendeeClient })
        {
            var list = (await client.GetFromJsonAsync<ApiResponse<PagedResultDto<EventListItemDto>>>("/api/events"))!.Data!;
            Assert.Equal(2, list.TotalCount);
            Assert.All(list.Items, item => Assert.Equal(EventStatus.Published, item.Status));
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/events/{orgADraft.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/events/{orgAPublished.Id}")).StatusCode);
        }

        // Organizer A sees all Published events + own Draft, but NOT Organizer B's Draft
        var orgAList = (await organizerAClient.GetFromJsonAsync<ApiResponse<PagedResultDto<EventListItemDto>>>("/api/events"))!.Data!;
        Assert.Equal(3, orgAList.TotalCount);
        Assert.Contains(orgAList.Items, e => e.Id == orgADraft.Id);
        Assert.Contains(orgAList.Items, e => e.Id == orgAPublished.Id);
        Assert.Contains(orgAList.Items, e => e.Id == orgBPublished.Id);
        Assert.DoesNotContain(orgAList.Items, e => e.Id == orgBDraft.Id);
        Assert.Equal(HttpStatusCode.OK, (await organizerAClient.GetAsync($"/api/events/{orgADraft.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await organizerAClient.GetAsync($"/api/events/{orgBDraft.Id}")).StatusCode);

        // Admin sees all 4 events
        var adminList = (await adminClient.GetFromJsonAsync<ApiResponse<PagedResultDto<EventListItemDto>>>("/api/events"))!.Data!;
        Assert.Equal(4, adminList.TotalCount);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync($"/api/events/{orgBDraft.Id}")).StatusCode);
    }

    [Fact]
    public async Task Ownership_Enforced_For_Organizers_While_Admin_Can_Manage_Any_Event()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerAClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var organizerBClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerBId);

        var category = await CreateCategoryAsync(adminClient, "Ownership");
        var orgAEvent = await CreateEventAsync(organizerAClient, category.Id, "OrgA Owned", EventStatus.Draft, daysFromNow: 9);

        // Organizer B cannot update, change status, cancel, or delete Organizer A's event
        Assert.Equal(HttpStatusCode.Forbidden, (await organizerBClient.PutAsJsonAsync($"/api/events/{orgAEvent.Id}", BuildUpdateRequest(category.Id, "Hijack"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await organizerBClient.PatchAsJsonAsync($"/api/events/{orgAEvent.Id}/status", new UpdateEventStatusRequest { Status = EventStatus.Published })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await organizerBClient.PatchAsync($"/api/events/{orgAEvent.Id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await organizerBClient.DeleteAsync($"/api/events/{orgAEvent.Id}")).StatusCode);

        // Admin can update, change status, cancel, and delete Organizer A's event
        Assert.Equal(HttpStatusCode.OK, (await adminClient.PutAsJsonAsync($"/api/events/{orgAEvent.Id}", BuildUpdateRequest(category.Id, "Admin Updated"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.PatchAsJsonAsync($"/api/events/{orgAEvent.Id}/status", new UpdateEventStatusRequest { Status = EventStatus.Published })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.PatchAsync($"/api/events/{orgAEvent.Id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.DeleteAsync($"/api/events/{orgAEvent.Id}")).StatusCode);
    }

    [Fact]
    public async Task Status_Endpoint_Enforces_Valid_Transitions()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);

        var category = await CreateCategoryAsync(adminClient, "Lifecycle");
        var draftEvent = await CreateEventAsync(organizerClient, category.Id, "Lifecycle Event", EventStatus.Draft, daysFromNow: 10);

        // Invalid enum value -> 400 BadRequest
        var invalidResp = await organizerClient.PatchAsJsonAsync($"/api/events/{draftEvent.Id}/status", new UpdateEventStatusRequest { Status = (EventStatus)999 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidResp.StatusCode);

        // Draft -> Completed is invalid -> 400 BadRequest
        var draftToCompleted = await organizerClient.PatchAsJsonAsync($"/api/events/{draftEvent.Id}/status", new UpdateEventStatusRequest { Status = EventStatus.Completed });
        Assert.Equal(HttpStatusCode.BadRequest, draftToCompleted.StatusCode);

        // Draft -> Published -> 200 OK
        var publishResp = await organizerClient.PatchAsJsonAsync($"/api/events/{draftEvent.Id}/status", new UpdateEventStatusRequest { Status = EventStatus.Published });
        Assert.Equal(HttpStatusCode.OK, publishResp.StatusCode);
        var published = (await publishResp.Content.ReadFromJsonAsync<ApiResponse<EventDetailsDto>>())!.Data!;
        Assert.Equal(EventStatus.Published, published.Status);

        // Published -> Draft blocked when active registrations exist -> 409 Conflict
        await factory.SeedRegistrationAsync(draftEvent.Id, factory.AttendeeId);
        var revertBlocked = await organizerClient.PatchAsJsonAsync($"/api/events/{draftEvent.Id}/status", new UpdateEventStatusRequest { Status = EventStatus.Draft });
        Assert.Equal(HttpStatusCode.Conflict, revertBlocked.StatusCode);

        // Published -> Completed -> 200 OK
        var completeResp = await organizerClient.PatchAsJsonAsync($"/api/events/{draftEvent.Id}/status", new UpdateEventStatusRequest { Status = EventStatus.Completed });
        Assert.Equal(HttpStatusCode.OK, completeResp.StatusCode);
        var completed = (await completeResp.Content.ReadFromJsonAsync<ApiResponse<EventDetailsDto>>())!.Data!;
        Assert.Equal(EventStatus.Completed, completed.Status);

        // Completed -> Published is blocked (terminal) -> 409 Conflict
        var fromCompleted = await organizerClient.PatchAsJsonAsync($"/api/events/{draftEvent.Id}/status", new UpdateEventStatusRequest { Status = EventStatus.Published });
        Assert.Equal(HttpStatusCode.Conflict, fromCompleted.StatusCode);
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
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);
        var cancelEnvelope = await cancelResp.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.True(cancelEnvelope!.Success);
        Assert.Null(cancelEnvelope.Data);
        Assert.Null(cancelEnvelope.Error);

        var cancelledDetails = (await organizerClient.GetFromJsonAsync<ApiResponse<EventDetailsDto>>($"/api/events/{eventWithReg.Id}"))!.Data;
        Assert.Equal(EventStatus.Cancelled, cancelledDetails!.Status);

        // Soft delete succeeds when no registrations exist
        var deleteResp = await organizerClient.DeleteAsync($"/api/events/{eventWithoutReg.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteResp.StatusCode);
        var deleteEnvelope = await deleteResp.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.True(deleteEnvelope!.Success);
        Assert.Null(deleteEnvelope.Data);
        Assert.Null(deleteEnvelope.Error);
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
        var url = $"/api/events?search=Cloud&categoryId={techCat.Id}&location=Seattle&fromDateUtc={from}&toDateUtc={to}&sortBy=price&isDescending=true&skip=0&take=1";

        var page1Envelope = await guestClient.GetFromJsonAsync<ApiResponse<PagedResultDto<EventListItemDto>>>(url);
        Assert.NotNull(page1Envelope);
        Assert.True(page1Envelope!.Success);
        Assert.Null(page1Envelope.Error);
        var page1 = page1Envelope.Data;
        Assert.NotNull(page1);
        Assert.Equal(2, page1!.TotalCount);
        Assert.Single(page1.Items);
        Assert.Equal("Cloud Summit B", page1.Items[0].Title);
        Assert.Equal(150m, page1.Items[0].TicketPrice);

        var page2Url = $"/api/events?search=Cloud&categoryId={techCat.Id}&location=Seattle&fromDateUtc={from}&toDateUtc={to}&sortBy=price&isDescending=true&skip=1&take=1";
        var page2Envelope = await guestClient.GetFromJsonAsync<ApiResponse<PagedResultDto<EventListItemDto>>>(page2Url);
        Assert.True(page2Envelope!.Success);
        Assert.Null(page2Envelope.Error);
        var page2 = page2Envelope.Data;
        Assert.Equal(2, page2!.TotalCount);
        Assert.Single(page2.Items);
        Assert.Equal("Cloud Summit C", page2.Items[0].Title);
    }

    [Theory]
    [InlineData("/api/events?skip=-1")]
    [InlineData("/api/events?take=0")]
    [InlineData("/api/events?take=101")]
    public async Task Search_Invalid_Pagination_Parameters_Return_400_ApiResponse(string url)
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var guestClient = factory.CreateClientAs(null);

        var response = await guestClient.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errorEnvelope = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.NotNull(errorEnvelope);
        Assert.False(errorEnvelope!.Success);
        Assert.Null(errorEnvelope.Data);
        Assert.False(string.IsNullOrWhiteSpace(errorEnvelope.Error));
    }

    [Fact]
    public async Task Event_Image_Upload_Validation_Replacement_And_Deletion_Work_Safely()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var orgAClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerAId);
        using var orgBClient = factory.CreateClientAs(UserRole.Organizer, factory.OrganizerBId);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee);
        using var guestClient = factory.CreateClientAs(null);

        var category = await CreateCategoryAsync(adminClient, "Media");
        var ev = await CreateEventAsync(orgAClient, category.Id, "Photo Summit", EventStatus.Published, daysFromNow: 10);

        var validPngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
        var validJpgBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46 };

        // Unauthorized / Forbidden checks
        using (var content = BuildImageContent(validPngBytes, "banner.png", "image/png"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await attendeeClient.PostAsync($"/api/events/{ev.Id}/image", content)).StatusCode);
        }

        using (var content = BuildImageContent(validPngBytes, "banner.png", "image/png"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await orgBClient.PostAsync($"/api/events/{ev.Id}/image", content)).StatusCode);
        }

        // Validation: invalid extension / spoofed magic bytes -> 400 BadRequest
        using (var badExt = BuildImageContent(validPngBytes, "script.exe", "image/png"))
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await orgAClient.PostAsync($"/api/events/{ev.Id}/image", badExt)).StatusCode);
        }

        using (var spoofed = BuildImageContent(Encoding.UTF8.GetBytes("not-a-png-file"), "fake.png", "image/png"))
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await orgAClient.PostAsync($"/api/events/{ev.Id}/image", spoofed)).StatusCode);
        }

        // Upload valid PNG -> 200 OK, ImageUrl stored and served via static files
        string firstImageUrl;
        using (var content = BuildImageContent(validPngBytes, "banner.png", "image/png"))
        {
            var uploadResp = await orgAClient.PostAsync($"/api/events/{ev.Id}/image", content);
            Assert.Equal(HttpStatusCode.OK, uploadResp.StatusCode);
            var envelope = await uploadResp.Content.ReadFromJsonAsync<ApiResponse<EventDetailsDto>>();
            Assert.True(envelope!.Success);
            Assert.NotNull(envelope.Data!.ImageUrl);
            Assert.StartsWith("/uploads/events/", envelope.Data.ImageUrl);
            Assert.EndsWith(".png", envelope.Data.ImageUrl);
            firstImageUrl = envelope.Data.ImageUrl!;
        }

        Assert.Equal(HttpStatusCode.OK, (await guestClient.GetAsync(firstImageUrl)).StatusCode);

        // Replace with JPG -> new file served, old PNG safely deleted (404)
        string secondImageUrl;
        using (var content = BuildImageContent(validJpgBytes, "cover.jpg", "image/jpeg"))
        {
            var replaceResp = await orgAClient.PostAsync($"/api/events/{ev.Id}/image", content);
            Assert.Equal(HttpStatusCode.OK, replaceResp.StatusCode);
            var envelope = await replaceResp.Content.ReadFromJsonAsync<ApiResponse<EventDetailsDto>>();
            Assert.True(envelope!.Success);
            secondImageUrl = envelope.Data!.ImageUrl!;
            Assert.NotEqual(firstImageUrl, secondImageUrl);
            Assert.EndsWith(".jpg", secondImageUrl);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await guestClient.GetAsync(firstImageUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await guestClient.GetAsync(secondImageUrl)).StatusCode);

        // Remove image -> ImageUrl becomes null and file is deleted (404)
        var deleteImgResp = await orgAClient.DeleteAsync($"/api/events/{ev.Id}/image");
        Assert.Equal(HttpStatusCode.OK, deleteImgResp.StatusCode);
        var afterDeleteImg = (await deleteImgResp.Content.ReadFromJsonAsync<ApiResponse<EventDetailsDto>>())!.Data!;
        Assert.Null(afterDeleteImg.ImageUrl);
        Assert.Equal(HttpStatusCode.NotFound, (await guestClient.GetAsync(secondImageUrl)).StatusCode);

        // Re-upload and delete the whole event -> image file is cleaned up on event delete
        string thirdImageUrl;
        using (var content = BuildImageContent(validPngBytes, "final.png", "image/png"))
        {
            var reuploadResp = await orgAClient.PostAsync($"/api/events/{ev.Id}/image", content);
            Assert.Equal(HttpStatusCode.OK, reuploadResp.StatusCode);
            thirdImageUrl = (await reuploadResp.Content.ReadFromJsonAsync<ApiResponse<EventDetailsDto>>())!.Data!.ImageUrl!;
        }

        Assert.Equal(HttpStatusCode.OK, (await guestClient.GetAsync(thirdImageUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await orgAClient.DeleteAsync($"/api/events/{ev.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await guestClient.GetAsync(thirdImageUrl)).StatusCode);
    }

    private static MultipartFormDataContent BuildImageContent(byte[] bytes, string fileName, string contentType)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", fileName);
        return form;
    }

    private static async Task<CategoryDto> CreateCategoryAsync(HttpClient client, string name)
    {
        var resp = await client.PostAsJsonAsync("/api/categories", new CreateCategoryRequest { Name = name });
        resp.EnsureSuccessStatusCode();
        var envelope = await resp.Content.ReadFromJsonAsync<ApiResponse<CategoryDto>>();
        Assert.True(envelope!.Success);
        return envelope.Data!;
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
        var envelope = await resp.Content.ReadFromJsonAsync<ApiResponse<EventDetailsDto>>();
        Assert.True(envelope!.Success);
        return envelope.Data!;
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
