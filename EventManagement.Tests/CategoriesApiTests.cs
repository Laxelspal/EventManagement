using System.Net;
using System.Net.Http.Json;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Application.DTOs.Events;
using EventManagement.Domain.Enums;
using EventManagement.Tests.TestInfrastructure;

namespace EventManagement.Tests;

public sealed class CategoriesApiTests
{
    [Fact]
    public async Task Admin_Can_Create_Update_Deactivate_And_SoftDelete_Category()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);
        using var guestClient = factory.CreateClientAs(null);

        // Create
        var createResponse = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest
        {
            Name = "Technology",
            Description = "Tech conferences and meetups"
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(created);
        Assert.Equal("technology", created!.Slug);
        Assert.True(created.IsActive);

        // Guest can read active category
        var guestList = await guestClient.GetFromJsonAsync<List<CategoryDto>>("/api/categories");
        Assert.Single(guestList!);

        // Update
        var updateResponse = await adminClient.PutAsJsonAsync($"/api/categories/{created.Id}", new UpdateCategoryRequest
        {
            Name = "Tech & AI",
            Description = "Updated description",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.Equal("tech-ai", updated!.Slug);

        // Deactivate
        var deactivateResponse = await adminClient.PatchAsync($"/api/categories/{created.Id}/deactivate", content: null);
        Assert.Equal(HttpStatusCode.NoContent, deactivateResponse.StatusCode);

        // Guest cannot see deactivated category even with includeInactive=true
        var guestAfterDeactivate = await guestClient.GetFromJsonAsync<List<CategoryDto>>("/api/categories?includeInactive=true");
        Assert.Empty(guestAfterDeactivate!);
        var guestGetById = await guestClient.GetAsync($"/api/categories/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, guestGetById.StatusCode);

        // Admin sees deactivated category with includeInactive=true
        var adminAfterDeactivate = await adminClient.GetFromJsonAsync<List<CategoryDto>>("/api/categories?includeInactive=true");
        Assert.Single(adminAfterDeactivate!);

        // Soft delete succeeds when no events exist
        var deleteResponse = await adminClient.DeleteAsync($"/api/categories/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var adminAfterDelete = await adminClient.GetFromJsonAsync<List<CategoryDto>>("/api/categories?includeInactive=true");
        Assert.Empty(adminAfterDelete!);

        // Recreating with same name succeeds because unique index is filtered on [IsDeleted] = 0
        var recreateResponse = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest
        {
            Name = "Tech & AI"
        });
        Assert.Equal(HttpStatusCode.Created, recreateResponse.StatusCode);
    }

    [Fact]
    public async Task NonAdmin_Roles_Cannot_Mutate_Categories()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var guestClient = factory.CreateClientAs(null);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer);

        var payload = new CreateCategoryRequest { Name = "Music" };

        var guestResp = await guestClient.PostAsJsonAsync("/api/categories", payload);
        var attendeeResp = await attendeeClient.PostAsJsonAsync("/api/categories", payload);
        var organizerResp = await organizerClient.PostAsJsonAsync("/api/categories", payload);

        Assert.Equal(HttpStatusCode.Unauthorized, guestResp.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, attendeeResp.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, organizerResp.StatusCode);
    }

    [Fact]
    public async Task Admin_Cannot_Delete_Category_With_Existing_Events()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);

        var catResp = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest { Name = "Workshops" });
        var category = await catResp.Content.ReadFromJsonAsync<CategoryDto>();

        var eventResp = await adminClient.PostAsJsonAsync("/api/events", new CreateEventRequest
        {
            CategoryId = category!.Id,
            Title = "EF Core Deep Dive",
            Description = "Hands-on workshop",
            VenueName = "Main Hall",
            StartAtUtc = DateTime.UtcNow.AddDays(5),
            EndAtUtc = DateTime.UtcNow.AddDays(5).AddHours(4),
            Capacity = 50,
            TicketPrice = 100m,
            Status = EventStatus.Published
        });
        Assert.Equal(HttpStatusCode.Created, eventResp.StatusCode);

        var deleteResp = await adminClient.DeleteAsync($"/api/categories/{category.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteResp.StatusCode);
    }
}
