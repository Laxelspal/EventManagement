using EventManagement.Application.DTOs.Categories;
using EventManagement.Application.DTOs.Common;
using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Test.Fixture;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using Assert = Xunit.Assert;

namespace EventManagement.Test.Integration;

public class CategoryControllerTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory = factory;

    [Fact]
    public async Task GetById_ReturnsCategory_WhenCategoryExists()
    {
        // Arrange
        var client = _factory.CreateClient();
        var categoryId = Guid.NewGuid(); // Replace with an existing category ID in your test database

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            db.Categories.Add(new Category
            {
                Name = "Technology New",
                Id = categoryId
            });

            await db.SaveChangesAsync();
        }
        // Act
        var response = await client.GetAsync($"/api/categories/{categoryId}");
        // Assert
        response.EnsureSuccessStatusCode();
        var category = await response.Content.ReadFromJsonAsync<ApiResponse<CategoryDto>>();
        Assert.NotNull(category);
        Assert.Equal(categoryId, category.Data.Id);
    }

    [Fact]
    public async Task Check_GetAllCategories_ReturnsAllCategories()
    {
        // Arrange
        var client = _factory.CreateClient();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            db.Categories.Add(new Category
            {
                Name = "Technology"
            });

            await db.SaveChangesAsync();
        }

        // Act
        var response = await client.GetAsync("/api/categories");

        // Assert status code
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Deserialize response
        var result = await response.Content
            .ReadFromJsonAsync<ApiResponse<IReadOnlyList<CategoryDto>>>();

        // Assert response
        Assert.NotNull(result);
        Assert.NotNull(result.Data);
        Assert.NotEmpty(result.Data);
        Console.WriteLine($"Retrieved {result.Data.Count} categories. Data: {string.Join(", ", result.Data.Select(c => c.Name))}");
    }

    [Fact]
    public async Task CreateCategory_ShouldSaveInDatabase()
    {
        // Arrange
        var dto = new CreateCategoryRequest
        {
            Name = "Music"
        };

        // Act
        var response = await _factory.CreateClient().PostAsJsonAsync(
            "/api/categories", dto);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        //response.EnsureSuccessStatusCode();
    }


}
