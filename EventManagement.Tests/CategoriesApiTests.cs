using System.Net;
using System.Net.Http.Json;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Application.DTOs.Common;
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
        var createdEnvelope = await createResponse.Content.ReadFromJsonAsync<ApiResponse<CategoryDto>>();
        Assert.True(createdEnvelope!.Success);
        Assert.Null(createdEnvelope.Error);
        var created = createdEnvelope.Data;
        Assert.NotNull(created);
        Assert.Equal("technology", created!.Slug);
        Assert.True(created.IsActive);

        // Guest can read active category
        var guestListEnvelope = await guestClient.GetFromJsonAsync<ApiResponse<List<CategoryDto>>>("/api/categories");
        Assert.True(guestListEnvelope!.Success);
        Assert.Single(guestListEnvelope.Data!);

        // Update
        var updateResponse = await adminClient.PutAsJsonAsync($"/api/categories/{created.Id}", new UpdateCategoryRequest
        {
            Name = "Tech & AI",
            Description = "Updated description",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updatedEnvelope = await updateResponse.Content.ReadFromJsonAsync<ApiResponse<CategoryDto>>();
        Assert.True(updatedEnvelope!.Success);
        Assert.Equal("tech-ai", updatedEnvelope.Data!.Slug);

        // Deactivate
        var deactivateResponse = await adminClient.PatchAsync($"/api/categories/{created.Id}/deactivate", content: null);
        Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);
        var deactivateEnvelope = await deactivateResponse.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.True(deactivateEnvelope!.Success);
        Assert.Null(deactivateEnvelope.Data);
        Assert.Null(deactivateEnvelope.Error);

        // Default list excludes deactivated category; includeInactive=true and GetById return it
        var guestDefaultAfterDeactivate = await guestClient.GetFromJsonAsync<ApiResponse<List<CategoryDto>>>("/api/categories");
        Assert.True(guestDefaultAfterDeactivate!.Success);
        Assert.Empty(guestDefaultAfterDeactivate.Data!);

        var guestAfterDeactivate = await guestClient.GetFromJsonAsync<ApiResponse<List<CategoryDto>>>("/api/categories?includeInactive=true");
        Assert.True(guestAfterDeactivate!.Success);
        Assert.Single(guestAfterDeactivate.Data!);

        var guestGetById = await guestClient.GetAsync($"/api/categories/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, guestGetById.StatusCode);

        // Admin sees deactivated category with includeInactive=true
        var adminAfterDeactivate = await adminClient.GetFromJsonAsync<ApiResponse<List<CategoryDto>>>("/api/categories?includeInactive=true");
        Assert.True(adminAfterDeactivate!.Success);
        Assert.Single(adminAfterDeactivate.Data!);

        // Soft delete succeeds when no events exist
        var deleteResponse = await adminClient.DeleteAsync($"/api/categories/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
        var deleteEnvelope = await deleteResponse.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.True(deleteEnvelope!.Success);
        Assert.Null(deleteEnvelope.Data);
        Assert.Null(deleteEnvelope.Error);

        var adminAfterDelete = await adminClient.GetFromJsonAsync<ApiResponse<List<CategoryDto>>>("/api/categories?includeInactive=true");
        Assert.True(adminAfterDelete!.Success);
        Assert.Empty(adminAfterDelete.Data!);

        // Recreating with same name succeeds because unique index is filtered on [IsDeleted] = 0
        var recreateResponse = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest
        {
            Name = "Tech & AI"
        });
        Assert.Equal(HttpStatusCode.Created, recreateResponse.StatusCode);
    }

    [Fact]
    public async Task Anonymous_And_NonAdmin_Clients_Can_Mutate_Categories_When_Unrestricted()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var guestClient = factory.CreateClientAs(null);
        using var attendeeClient = factory.CreateClientAs(UserRole.Attendee);
        using var organizerClient = factory.CreateClientAs(UserRole.Organizer);

        var guestResp = await guestClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest { Name = "Music" });
        var attendeeResp = await attendeeClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest { Name = "Sports" });
        var organizerResp = await organizerClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest { Name = "Art" });

        Assert.Equal(HttpStatusCode.Created, guestResp.StatusCode);
        Assert.Equal(HttpStatusCode.Created, attendeeResp.StatusCode);
        Assert.Equal(HttpStatusCode.Created, organizerResp.StatusCode);
    }

    [Fact]
    public async Task Admin_Cannot_Delete_Category_With_Existing_Events()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        using var adminClient = factory.CreateClientAs(UserRole.Admin);

        var catResp = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest { Name = "Workshops" });
        var category = (await catResp.Content.ReadFromJsonAsync<ApiResponse<CategoryDto>>())!.Data;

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
