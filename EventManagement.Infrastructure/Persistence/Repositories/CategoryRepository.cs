using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Linq.Dynamic.Core;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class CategoryRepository : EfRepository<Category>, ICategoryRepository
{
    public CategoryRepository(AppDbContext dbContext) : base(dbContext)
    {
    }

    public async Task<IReadOnlyList<Category>> ListAsync(
        CategoryQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        return await DbSet.AsNoTracking()
            .WhereIf(!query.IncludeInactive, c => c.IsActive)
            .OrderBy(string.IsNullOrWhiteSpace(query.SortBy) ? "Name asc" : query.SortBy)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsByNameAsync(
        string name,
        Guid? excludeCategoryId = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = name.Trim().ToLower();
        return DbSet.AsNoTracking().AnyAsync(
            c => c.Name.ToLower() == normalized && (!excludeCategoryId.HasValue || c.Id != excludeCategoryId.Value),
            cancellationToken);
    }

    public Task<bool> ExistsBySlugAsync(
        string slug,
        Guid? excludeCategoryId = null,
        CancellationToken cancellationToken = default)
    {
        return DbSet.AsNoTracking().AnyAsync(
            c => c.Slug == slug && (!excludeCategoryId.HasValue || c.Id != excludeCategoryId.Value),
            cancellationToken);
    }

    public Task<bool> HasEventsAsync(Guid categoryId, CancellationToken cancellationToken = default)
        => DbContext.Events.AsNoTracking().AnyAsync(e => e.CategoryId == categoryId, cancellationToken);
}
