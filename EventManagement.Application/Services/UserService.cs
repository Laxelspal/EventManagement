using AutoMapper;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Users;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;
using EventManagement.Domain.Inputs;

namespace EventManagement.Application.Services;

public sealed class UserService : IUserService
{
    private readonly IUserRepository _userRepository;
    private readonly IIdentityUserProvisioner _identityUserProvisioner;
    private readonly ICurrentUserService _currentUserService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public UserService(
        IUserRepository userRepository,
        IIdentityUserProvisioner identityUserProvisioner,
        ICurrentUserService currentUserService,
        IUnitOfWork unitOfWork,
        IMapper mapper)
    {
        _userRepository = userRepository;
        _identityUserProvisioner = identityUserProvisioner;
        _currentUserService = currentUserService;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<ServiceResult<PagedResultDto<UserSummaryDto>>> SearchAsync(
        UserQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = ValidateSearchQuery(query);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<PagedResultDto<UserSummaryDto>>.BadRequest(string.Join(" ", validationErrors));
        }

        var normalized = new UserQueryParameters
        {
            Search = query.GetNormalizedSearch(),
            Role = query.Role,
            IsActive = query.IsActive,
            SortBy = query.GetNormalizedSortBy(UserConstants.DefaultSortBy),
            IsDescending = query.IsDescending,
            Skip = query.GetNormalizedSkip(),
            Take = query.GetNormalizedTake()
        };

        var page = await _userRepository.SearchAsync(normalized, cancellationToken);
        return ServiceResult<PagedResultDto<UserSummaryDto>>.Ok(_mapper.Map<PagedResultDto<UserSummaryDto>>(page));
    }

    public async Task<ServiceResult<UserDetailsDto>> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId is null)
        {
            return ServiceResult<UserDetailsDto>.Unauthorized(UserConstants.Errors.UserIdClaimRequired);
        }

        var isAdmin = _currentUserService.IsInRole(RoleConstants.Admin);
        if (!isAdmin && currentUserId.Value != id)
        {
            return ServiceResult<UserDetailsDto>.Forbidden(UserConstants.Errors.ViewProfileForbidden);
        }

        var user = await _userRepository.GetDetailsByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return ServiceResult<UserDetailsDto>.NotFound(string.Format(UserConstants.Errors.UserNotFoundByIdFormat, id));
        }

        return ServiceResult<UserDetailsDto>.Ok(_mapper.Map<UserDetailsDto>(user));
    }

    public async Task<ServiceResult<UserDetailsDto>> CreateAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = ValidateCreateUserRequest(request);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<UserDetailsDto>.BadRequest(string.Join(" ", validationErrors));
        }

        var result = await _identityUserProvisioner.CreateUserAsync(
            _mapper.Map<CreateIdentityUserRequest>(request),
            cancellationToken);

        if (!result.IsSuccess)
        {
            return ForwardFailure<UserDetailsDto>(result);
        }

        return ServiceResult<UserDetailsDto>.Created(_mapper.Map<UserDetailsDto>(result.Data!));
    }

    public async Task<ServiceResult<UserDetailsDto>> UpdateProfileAsync(
        Guid id,
        UpdateUserProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId is null)
        {
            return ServiceResult<UserDetailsDto>.Unauthorized(UserConstants.Errors.UserIdClaimRequired);
        }

        var isAdmin = _currentUserService.IsInRole(RoleConstants.Admin);
        if (!isAdmin && currentUserId.Value != id)
        {
            return ServiceResult<UserDetailsDto>.Forbidden(UserConstants.Errors.UpdateProfileForbidden);
        }

        if (!isAdmin && request.Role.HasValue)
        {
            return ServiceResult<UserDetailsDto>.Forbidden(UserConstants.Errors.OnlyAdminsCanChangeRoles);
        }

        var validationErrors = ValidateUpdateProfileRequest(request, isAdmin, currentUserId.Value, id);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<UserDetailsDto>.BadRequest(string.Join(" ", validationErrors));
        }

        var user = await _userRepository.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return ServiceResult<UserDetailsDto>.NotFound(string.Format(UserConstants.Errors.UserNotFoundByIdFormat, id));
        }

        if (isAdmin && request.Role.HasValue)
        {
            user.Role = request.Role.Value;
        }

        var fullName = request.FullName!.Trim();
        var phoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();

        var input = _mapper.Map<UpdateUserProfileInput>(request);
        input.FullName = fullName;
        input.PhoneNumber = phoneNumber;

        _mapper.Map(input, user);

        _userRepository.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _identityUserProvisioner.SyncPhoneNumberAsync(user.Id, phoneNumber, cancellationToken);

        var updated = await _userRepository.GetDetailsByIdAsync(user.Id, cancellationToken);
        return ServiceResult<UserDetailsDto>.Ok(_mapper.Map<UserDetailsDto>(updated ?? user));
    }

    public async Task<ServiceResult<UserDetailsDto>> UpdateStatusAsync(
        Guid id,
        UpdateUserStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId is null)
        {
            return ServiceResult<UserDetailsDto>.Unauthorized(UserConstants.Errors.UserIdClaimRequired);
        }

        var validationErrors = ValidateUpdateStatusRequest(request, currentUserId.Value, id);
        if (validationErrors.Count > 0)
        {
            return ServiceResult<UserDetailsDto>.BadRequest(string.Join(" ", validationErrors));
        }

        var user = await _userRepository.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return ServiceResult<UserDetailsDto>.NotFound(string.Format(UserConstants.Errors.UserNotFoundByIdFormat, id));
        }

        user.IsActive = request.IsActive!.Value;
        _userRepository.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var updated = await _userRepository.GetDetailsByIdAsync(user.Id, cancellationToken);
        return ServiceResult<UserDetailsDto>.Ok(_mapper.Map<UserDetailsDto>(updated ?? user));
    }

    private static List<string> ValidateSearchQuery(UserQueryParameters query)
    {
        var errors = new List<string>();
        if (query.Role.HasValue && !Enum.IsDefined(query.Role.Value))
        {
            errors.Add(UserConstants.Errors.InvalidRoleFilter);
        }

        return errors;
    }

    private static List<string> ValidateCreateUserRequest(CreateUserRequest request)
    {
        var errors = new List<string>();
        if (!Enum.IsDefined(request.Role))
        {
            errors.Add(UserConstants.Errors.InvalidRole);
        }

        return errors;
    }

    private static List<string> ValidateUpdateProfileRequest(
        UpdateUserProfileRequest request,
        bool isAdmin,
        Guid currentUserId,
        Guid targetUserId)
    {
        var errors = new List<string>();

        var fullName = request.FullName?.Trim() ?? string.Empty;
        if (fullName.Length is < UserConstants.MinFullNameLength or > UserConstants.MaxFullNameLength)
        {
            errors.Add(ValidationConstants.FullNameLength);
        }

        var phoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        if (phoneNumber is not null && phoneNumber.Length > UserConstants.MaxPhoneNumberLength)
        {
            errors.Add(ValidationConstants.PhoneNumberLength);
        }

        if (request.Role.HasValue && !Enum.IsDefined(request.Role.Value))
        {
            errors.Add(UserConstants.Errors.InvalidRole);
        }
        else if (isAdmin && request.Role.HasValue && currentUserId == targetUserId && request.Role.Value != UserRole.Admin)
        {
            errors.Add(UserConstants.Errors.AdminCannotDemoteSelf);
        }

        return errors;
    }

    private static List<string> ValidateUpdateStatusRequest(
        UpdateUserStatusRequest request,
        Guid currentUserId,
        Guid targetUserId)
    {
        var errors = new List<string>();

        if (!request.IsActive.HasValue)
        {
            errors.Add(ValidationConstants.IsActiveRequired);
            return errors;
        }

        if (currentUserId == targetUserId && !request.IsActive.Value)
        {
            errors.Add(UserConstants.Errors.AdminCannotDeactivateSelf);
        }

        return errors;
    }

    private static ServiceResult<T> ForwardFailure<T>(ServiceResult failure) => failure.StatusCode switch
    {
        401 => ServiceResult<T>.Unauthorized(failure.Error ?? ValidationConstants.DefaultUnauthorized),
        403 => ServiceResult<T>.Forbidden(failure.Error ?? ValidationConstants.DefaultForbidden),
        404 => ServiceResult<T>.NotFound(failure.Error ?? ValidationConstants.DefaultNotFound),
        409 => ServiceResult<T>.Conflict(failure.Error ?? ValidationConstants.DefaultConflict),
        _ => ServiceResult<T>.BadRequest(failure.Error ?? ValidationConstants.DefaultRequestFailed)
    };
}
