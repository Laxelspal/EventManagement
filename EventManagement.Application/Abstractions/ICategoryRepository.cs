using EventManagement.Application.DTOs.Categories;
using EventManagement.Domain.Entities;

namespace EventManagement.Application.Abstractions;

public interface ICategoryRepository : IRepository<Category>
{
    Task<IReadOnlyList<Category>> ListAsync(CategoryQueryParameters query, CancellationToken cancellationToken = default);
    Task<bool> ExistsByNameAsync(string name, Guid? excludeCategoryId = null, CancellationToken cancellationToken = default);
    Task<bool> ExistsBySlugAsync(string slug, Guid? excludeCategoryId = null, CancellationToken cancellationToken = default);
    Task<bool> HasEventsAsync(Guid categoryId, CancellationToken cancellationToken = default);
}
