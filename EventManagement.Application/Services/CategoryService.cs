using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Categories;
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

    public async Task<ServiceResult<IReadOnlyList<CategoryDto>>> GetAllAsync(
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var effectiveIncludeInactive = includeInactive && _currentUserService.IsInRole(nameof(UserRole.Admin));
        var categories = await _categoryRepository.ListAsync(effectiveIncludeInactive, cancellationToken);
        return ServiceResult<IReadOnlyList<CategoryDto>>.Ok(categories.Select(MapToDto).ToList());
    }

    public async Task<ServiceResult<CategoryDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await _categoryRepository.GetByIdAsync(id, cancellationToken);
        if (category is null || (!category.IsActive && !_currentUserService.IsInRole(nameof(UserRole.Admin))))
        {
            return ServiceResult<CategoryDto>.NotFound($"Category '{id}' was not found.");
        }

        return ServiceResult<CategoryDto>.Ok(MapToDto(category));
    }

    public async Task<ServiceResult<CategoryDto>> CreateAsync(
        CreateCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalized = await ValidateAndNormalizeAsync(
            request.Name,
            request.Description,
            excludeCategoryId: null,
            cancellationToken);

        if (!normalized.IsSuccess)
        {
            return normalized.StatusCode == 409
                ? ServiceResult<CategoryDto>.Conflict(normalized.Error!)
                : ServiceResult<CategoryDto>.BadRequest(normalized.Error!);
        }

        var (name, slug, description) = normalized.Data;
        var category = new Category
        {
            Name = name,
            Slug = slug,
            Description = description,
            IsActive = true
        };

        await _categoryRepository.AddAsync(category, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ServiceResult<CategoryDto>.Created(MapToDto(category));
    }

    public async Task<ServiceResult<CategoryDto>> UpdateAsync(
        Guid id,
        UpdateCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        var category = await _categoryRepository.GetByIdAsync(id, cancellationToken);
        if (category is null)
        {
            return ServiceResult<CategoryDto>.NotFound($"Category '{id}' was not found.");
        }

        var normalized = await ValidateAndNormalizeAsync(
            request.Name,
            request.Description,
            excludeCategoryId: id,
            cancellationToken);

        if (!normalized.IsSuccess)
        {
            return normalized.StatusCode == 409
                ? ServiceResult<CategoryDto>.Conflict(normalized.Error!)
                : ServiceResult<CategoryDto>.BadRequest(normalized.Error!);
        }

        var (name, slug, description) = normalized.Data;
        category.Name = name;
        category.Slug = slug;
        category.Description = description;
        category.IsActive = request.IsActive;

        _categoryRepository.Update(category);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ServiceResult<CategoryDto>.Ok(MapToDto(category));
    }

    public async Task<ServiceResult> DeactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await _categoryRepository.GetByIdAsync(id, cancellationToken);
        if (category is null)
        {
            return ServiceResult.NotFound($"Category '{id}' was not found.");
        }

        if (!category.IsActive)
        {
            return ServiceResult.Ok();
        }

        category.IsActive = false;
        _categoryRepository.Update(category);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await _categoryRepository.GetByIdAsync(id, cancellationToken);
        if (category is null)
        {
            return ServiceResult.NotFound($"Category '{id}' was not found.");
        }

        if (await _categoryRepository.HasEventsAsync(id, cancellationToken))
        {
            return ServiceResult.Conflict("Cannot delete a category that has events. Deactivate the category instead.");
        }

        _categoryRepository.Remove(category);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ServiceResult.Ok();
    }

    private async Task<ServiceResult<(string Name, string Slug, string? Description)>> ValidateAndNormalizeAsync(
        string rawName,
        string? rawDescription,
        Guid? excludeCategoryId,
        CancellationToken cancellationToken)
    {
        var name = rawName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<(string, string, string?)>.BadRequest("Category name is required.");
        }

        var slug = SlugGenerator.ToSlug(name);
        if (string.IsNullOrWhiteSpace(slug))
        {
            return ServiceResult<(string, string, string?)>.BadRequest("Category name must contain alphanumeric characters.");
        }

        if (await _categoryRepository.ExistsByNameAsync(name, excludeCategoryId, cancellationToken))
        {
            return ServiceResult<(string, string, string?)>.Conflict($"A category named '{name}' already exists.");
        }

        if (await _categoryRepository.ExistsBySlugAsync(slug, excludeCategoryId, cancellationToken))
        {
            return ServiceResult<(string, string, string?)>.Conflict($"A category with slug '{slug}' already exists.");
        }

        var description = string.IsNullOrWhiteSpace(rawDescription) ? null : rawDescription.Trim();
        return ServiceResult<(string, string, string?)>.Ok((name, slug, description));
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
