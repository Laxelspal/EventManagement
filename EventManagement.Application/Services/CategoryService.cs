using AutoMapper;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Domain.Inputs;

namespace EventManagement.Application.Services;

public sealed class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _categoryRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public CategoryService(
        ICategoryRepository categoryRepository,
        ICurrentUserService currentUserService,
        IUnitOfWork unitOfWork,
        IMapper mapper)
    {
        _categoryRepository = categoryRepository;
        _currentUserService = currentUserService;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<ServiceResult<IReadOnlyList<CategoryDto>>> GetAllAsync(
        CategoryQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var normalized = new CategoryQueryParameters
        {
            IncludeInactive = query.IncludeInactive && _currentUserService.IsInRole(nameof(UserRole.Admin)),
            SortBy = string.IsNullOrWhiteSpace(query.SortBy) ? "Name asc" : query.SortBy.Trim()
        };

        var categories = await _categoryRepository.ListAsync(normalized, cancellationToken);
        return ServiceResult<IReadOnlyList<CategoryDto>>.Ok(_mapper.Map<IReadOnlyList<CategoryDto>>(categories));
    }

    public async Task<ServiceResult<CategoryDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await _categoryRepository.GetByIdAsync(id, cancellationToken);
        if (category is null)
        {
            return ServiceResult<CategoryDto>.NotFound($"Category '{id}' was not found.");
        }

        return ServiceResult<CategoryDto>.Ok(_mapper.Map<CategoryDto>(category));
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
        var input = _mapper.Map<CreateCategoryInput>(request);
        input.Name = name;
        input.Slug = slug;
        input.Description = description;

        var category = _mapper.Map<Category>(input);

        await _categoryRepository.AddAsync(category, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ServiceResult<CategoryDto>.Created(_mapper.Map<CategoryDto>(category));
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
        var input = _mapper.Map<UpdateCategoryInput>(request);
        input.Name = name;
        input.Slug = slug;
        input.Description = description;

        _mapper.Map(input, category);

        _categoryRepository.Update(category);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ServiceResult<CategoryDto>.Ok(_mapper.Map<CategoryDto>(category));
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
}
