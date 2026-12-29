using EventManagement.Application.DTOs.Categories;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Test.Fixture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using Assert = Xunit.Assert;

namespace EventManagement.Test.Integration;

public class CategoryIntegrationTests : IClassFixture<SqlServerFixture>, IAsyncLifetime
{
    private readonly SqlServerWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public CategoryIntegrationTests(SqlServerFixture serverFixture)
    {
        _factory = new SqlServerWebApplicationFactory(serverFixture.ConnectionString);
        _client = _factory.CreateClient();
    }
    public async Task InitializeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Ensure the database is created
        await db.Database.MigrateAsync();
    }
    public Task DisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();

        return Task.CompletedTask;
    }

    [Fact]
    public async Task CreateCategory_ShouldSaveCategoryInDb()
    {
        // Arrange
        var newCategory = new CategoryDto
        {
            Name = "Test Category"
        };
        // Act
        var response = await _client.PostAsJsonAsync("/api/categories", newCategory);
        response.EnsureSuccessStatusCode();
        // Assert
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var savedCategory = await db.Categories.FirstOrDefaultAsync(c => c.Name == "Test Category");
        Assert.NotNull(savedCategory);
        Assert.Equal("Test Category", savedCategory.Name);
    }


}
