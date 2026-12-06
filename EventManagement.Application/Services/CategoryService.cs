using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public sealed class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _categoryRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IUnitOfWork _unitOfWork;

    public CategoryService(
        ICategoryRepository categoryRepository,
        ICurrentUserService currentUserService,
        IUnitOfWork unitOfWork)
    {
        _categoryRepository = categoryRepository;
        _currentUserService = currentUserService;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var effectiveIncludeInactive = includeInactive && _currentUserService.IsInRole(nameof(UserRole.Admin));
        var categories = await _categoryRepository.ListAsync(effectiveIncludeInactive, cancellationToken);
        return categories.Select(MapToDto).ToList();
    }

    public async Task<CategoryDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await _categoryRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Category '{id}' was not found.");

        if (!category.IsActive && !_currentUserService.IsInRole(nameof(UserRole.Admin)))
        {
            throw new NotFoundException($"Category '{id}' was not found.");
        }

        return MapToDto(category);
    }

    public async Task<CategoryDto> CreateAsync(
        CreateCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        var (name, slug, description) = await ValidateAndNormalizeAsync(
            request.Name,
            request.Description,
            excludeCategoryId: null,
            cancellationToken);

        var category = new Category
        {
            Name = name,
            Slug = slug,
            Description = description,
            IsActive = true
        };

        await _categoryRepository.AddAsync(category, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToDto(category);
    }

    public async Task<CategoryDto> UpdateAsync(
        Guid id,
        UpdateCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        var category = await _categoryRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Category '{id}' was not found.");

        var (name, slug, description) = await ValidateAndNormalizeAsync(
            request.Name,
            request.Description,
            excludeCategoryId: id,
            cancellationToken);

        category.Name = name;
        category.Slug = slug;
        category.Description = description;
        category.IsActive = request.IsActive;

        _categoryRepository.Update(category);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToDto(category);
    }

    public async Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await _categoryRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Category '{id}' was not found.");

        if (!category.IsActive)
        {
            return;
        }

        category.IsActive = false;
        _categoryRepository.Update(category);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await _categoryRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Category '{id}' was not found.");

        if (await _categoryRepository.HasEventsAsync(id, cancellationToken))
        {
            throw new ConflictException("Cannot delete a category that has events. Deactivate the category instead.");
        }

        _categoryRepository.Remove(category);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<(string Name, string Slug, string? Description)> ValidateAndNormalizeAsync(
        string rawName,
        string? rawDescription,
        Guid? excludeCategoryId,
        CancellationToken cancellationToken)
    {
        var name = rawName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new BusinessValidationException(nameof(CreateCategoryRequest.Name), "Category name is required.");
        }

        var slug = SlugGenerator.ToSlug(name);
        if (string.IsNullOrWhiteSpace(slug))
        {
            throw new BusinessValidationException(nameof(CreateCategoryRequest.Name), "Category name must contain alphanumeric characters.");
        }

        if (await _categoryRepository.ExistsByNameAsync(name, excludeCategoryId, cancellationToken))
        {
            throw new ConflictException($"A category named '{name}' already exists.");
        }

        if (await _categoryRepository.ExistsBySlugAsync(slug, excludeCategoryId, cancellationToken))
        {
            throw new ConflictException($"A category with slug '{slug}' already exists.");
        }

        var description = string.IsNullOrWhiteSpace(rawDescription) ? null : rawDescription.Trim();
        return (name, slug, description);
    }

    private static CategoryDto MapToDto(Category category) => new()
    {
        Id = category.Id,
        Name = category.Name,
        Slug = category.Slug,
        Description = category.Description,
        IsActive = category.IsActive,
        CreatedAt = category.CreatedAt
    };
}
