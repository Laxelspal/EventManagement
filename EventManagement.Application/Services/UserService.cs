using AutoMapper;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Users;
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
        if (query.Role.HasValue && !Enum.IsDefined(query.Role.Value))
        {
            return ServiceResult<PagedResultDto<UserSummaryDto>>.BadRequest("Invalid user role filter.");
        }

        var normalized = new UserQueryParameters
        {
            Search = query.GetNormalizedSearch(),
            Role = query.Role,
            IsActive = query.IsActive,
            SortBy = query.GetNormalizedSortBy("CreatedAt asc, FullName asc"),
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
            return ServiceResult<UserDetailsDto>.Unauthorized("Authenticated user identifier claim is required.");
        }

        var isAdmin = _currentUserService.IsInRole(nameof(UserRole.Admin));
        if (!isAdmin && currentUserId.Value != id)
        {
            return ServiceResult<UserDetailsDto>.Forbidden("You do not have permission to view this user profile.");
        }

        var user = await _userRepository.GetDetailsByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return ServiceResult<UserDetailsDto>.NotFound($"User '{id}' was not found.");
        }

        return ServiceResult<UserDetailsDto>.Ok(_mapper.Map<UserDetailsDto>(user));
    }

    public async Task<ServiceResult<UserDetailsDto>> CreateAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.Role))
        {
            return ServiceResult<UserDetailsDto>.BadRequest("Invalid user role.");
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
            return ServiceResult<UserDetailsDto>.Unauthorized("Authenticated user identifier claim is required.");
        }

        var isAdmin = _currentUserService.IsInRole(nameof(UserRole.Admin));
        if (!isAdmin && currentUserId.Value != id)
        {
            return ServiceResult<UserDetailsDto>.Forbidden("You do not have permission to update this user profile.");
        }

        if (!isAdmin && request.Role.HasValue)
        {
            return ServiceResult<UserDetailsDto>.Forbidden("Only administrators can change user roles.");
        }

        var fullName = request.FullName?.Trim() ?? string.Empty;
        if (fullName.Length is < 2 or > 150)
        {
            return ServiceResult<UserDetailsDto>.BadRequest("Full name must be between 2 and 150 characters.");
        }

        var phoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        if (phoneNumber is not null && phoneNumber.Length > 30)
        {
            return ServiceResult<UserDetailsDto>.BadRequest("Phone number must be at most 30 characters.");
        }

        if (request.Role.HasValue && !Enum.IsDefined(request.Role.Value))
        {
            return ServiceResult<UserDetailsDto>.BadRequest("Invalid user role.");
        }

        var user = await _userRepository.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return ServiceResult<UserDetailsDto>.NotFound($"User '{id}' was not found.");
        }

        if (isAdmin && request.Role.HasValue)
        {
            if (currentUserId.Value == id && request.Role.Value != UserRole.Admin)
            {
                return ServiceResult<UserDetailsDto>.BadRequest("Administrators cannot demote their own role.");
            }

            user.Role = request.Role.Value;
        }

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
            return ServiceResult<UserDetailsDto>.Unauthorized("Authenticated user identifier claim is required.");
        }

        if (!request.IsActive.HasValue)
        {
            return ServiceResult<UserDetailsDto>.BadRequest("IsActive is required.");
        }

        if (currentUserId.Value == id && !request.IsActive.Value)
        {
            return ServiceResult<UserDetailsDto>.BadRequest("Administrators cannot deactivate their own account.");
        }

        var user = await _userRepository.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return ServiceResult<UserDetailsDto>.NotFound($"User '{id}' was not found.");
        }

        user.IsActive = request.IsActive.Value;
        _userRepository.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var updated = await _userRepository.GetDetailsByIdAsync(user.Id, cancellationToken);
        return ServiceResult<UserDetailsDto>.Ok(_mapper.Map<UserDetailsDto>(updated ?? user));
    }

    private static ServiceResult<T> ForwardFailure<T>(ServiceResult failure) => failure.StatusCode switch
    {
        401 => ServiceResult<T>.Unauthorized(failure.Error ?? "Unauthorized."),
        403 => ServiceResult<T>.Forbidden(failure.Error ?? "Forbidden."),
        404 => ServiceResult<T>.NotFound(failure.Error ?? "Not found."),
        409 => ServiceResult<T>.Conflict(failure.Error ?? "Conflict."),
        _ => ServiceResult<T>.BadRequest(failure.Error ?? "Request failed.")
    };
}
