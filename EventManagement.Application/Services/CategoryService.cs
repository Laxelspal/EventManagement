using AutoMapper;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Categories;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Inputs;

namespace EventManagement.Application.Services;

public sealed class CategoryService(
    ICategoryRepository categoryRepository,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork,
    IMapper mapper) : ICategoryService
{
    private readonly ICategoryRepository _categoryRepository = categoryRepository;
    private readonly ICurrentUserService _currentUserService = currentUserService;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IMapper _mapper = mapper;

    public async Task<ServiceResult<IReadOnlyList<CategoryDto>>> GetAllAsync(
        CategoryQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var normalized = new CategoryQueryParameters
        {
            IncludeInactive = query.IncludeInactive && _currentUserService.IsInRole(RoleConstants.Admin),
            SortBy = string.IsNullOrWhiteSpace(query.SortBy) ? CategoryConstants.DefaultSortBy : query.SortBy.Trim()
        };

        var categories = await _categoryRepository.ListAsync(normalized, cancellationToken);
        return ServiceResult<IReadOnlyList<CategoryDto>>.Ok(_mapper.Map<IReadOnlyList<CategoryDto>>(categories));
    }

    public async Task<ServiceResult<CategoryDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await _categoryRepository.GetByIdAsync(id, cancellationToken);
        if (category is null)
        {
            return ServiceResult<CategoryDto>.NotFound(string.Format(CategoryConstants.Errors.NotFoundFormat, id));
        }

        return ServiceResult<CategoryDto>.Ok(_mapper.Map<CategoryDto>(category));
    }

    public async Task<ServiceResult<CategoryDto>> CreateAsync(
        CreateCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = ValidateCategoryRequest(request.Name);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<CategoryDto>.BadRequest(string.Join(" ", validationErrors));
        }

        var name = request.Name.Trim();
        var slug = SlugGenerator.ToSlug(name);

        var conflictError = await ValidateCategoryUniquenessAsync(name, slug, excludeCategoryId: null, cancellationToken);
        if (conflictError is not null)
        {
            return ServiceResult<CategoryDto>.Conflict(conflictError);
        }

        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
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
        var validationErrors = ValidateCategoryRequest(request.Name);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<CategoryDto>.BadRequest(string.Join(" ", validationErrors));
        }

        var category = await _categoryRepository.GetByIdAsync(id, cancellationToken);
        if (category is null)
        {
            return ServiceResult<CategoryDto>.NotFound(string.Format(CategoryConstants.Errors.NotFoundFormat, id));
        }

        var name = request.Name.Trim();
        var slug = SlugGenerator.ToSlug(name);

        var conflictError = await ValidateCategoryUniquenessAsync(name, slug, excludeCategoryId: id, cancellationToken);
        if (conflictError is not null)
        {
            return ServiceResult<CategoryDto>.Conflict(conflictError);
        }

        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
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
            return ServiceResult.NotFound(string.Format(CategoryConstants.Errors.NotFoundFormat, id));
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
            return ServiceResult.NotFound(string.Format(CategoryConstants.Errors.NotFoundFormat, id));
        }

        if (await _categoryRepository.HasEventsAsync(id, cancellationToken))
        {
            return ServiceResult.Conflict(CategoryConstants.Errors.CannotDeleteWithEvents);
        }

        _categoryRepository.Remove(category);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ServiceResult.Ok();
    }

    private static List<string> ValidateCategoryRequest(string? rawName)
    {
        var errors = new List<string>();
        var name = rawName?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(name))
        {
            errors.Add(CategoryConstants.Errors.NameRequired);
            return errors;
        }

        var slug = SlugGenerator.ToSlug(name);
        if (string.IsNullOrWhiteSpace(slug))
        {
            errors.Add(CategoryConstants.Errors.NameAlphanumericRequired);
        }

        return errors;
    }

    private async Task<string?> ValidateCategoryUniquenessAsync(
        string name,
        string slug,
        Guid? excludeCategoryId,
        CancellationToken cancellationToken)
    {
        if (await _categoryRepository.ExistsByNameAsync(name, excludeCategoryId, cancellationToken))
        {
            return string.Format(CategoryConstants.Errors.DuplicateNameFormat, name);
        }

        if (await _categoryRepository.ExistsBySlugAsync(slug, excludeCategoryId, cancellationToken))
        {
            return string.Format(CategoryConstants.Errors.DuplicateSlugFormat, slug);
        }

        return null;
    }
}
