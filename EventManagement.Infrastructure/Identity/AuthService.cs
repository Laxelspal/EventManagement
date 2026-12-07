using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Auth;
using EventManagement.Application.DTOs.Users;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Identity;

/// <summary>
/// Registration and login backed by ASP.NET Core Identity (password hashing + lockout).
/// The domain <see cref="User"/> is the single source of truth for role and active status.
/// </summary>
public sealed class AuthService : IAuthService
{
    private const string InvalidCredentialsMessage = "Invalid email or password.";

    private readonly AppDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IIdentityUserProvisioner _identityUserProvisioner;
    private readonly IJwtTokenGenerator _tokenGenerator;
    private readonly ICurrentUserService _currentUserService;

    public AuthService(
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IIdentityUserProvisioner identityUserProvisioner,
        IJwtTokenGenerator tokenGenerator,
        ICurrentUserService currentUserService)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _identityUserProvisioner = identityUserProvisioner;
        _tokenGenerator = tokenGenerator;
        _currentUserService = currentUserService;
    }

    public async Task<ServiceResult<AuthResponse>> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await _identityUserProvisioner.CreateUserAsync(
            new CreateIdentityUserRequest
            {
                FullName = request.FullName,
                Email = request.Email,
                Password = request.Password,
                ConfirmPassword = request.ConfirmPassword,
                PhoneNumber = request.PhoneNumber,
                Role = UserRole.Attendee // Never taken from the client.
            },
            cancellationToken);

        if (!created.IsSuccess)
        {
            return created.StatusCode == 409
                ? ServiceResult<AuthResponse>.Conflict(created.Error!)
                : ServiceResult<AuthResponse>.BadRequest(created.Error!);
        }

        return ServiceResult<AuthResponse>.Created(BuildAuthResponse(created.Data!));
    }

    public async Task<ServiceResult<AuthResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(request.Password))
        {
            return ServiceResult<AuthResponse>.Unauthorized(InvalidCredentialsMessage);
        }

        var normalizedEmail = _userManager.NormalizeEmail(email);
        var appUser = await _userManager.Users
            .Include(u => u.DomainUser)
            .SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (appUser is null)
        {
            // Same message as a wrong password to prevent account enumeration.
            return ServiceResult<AuthResponse>.Unauthorized(InvalidCredentialsMessage);
        }

        if (await _userManager.IsLockedOutAsync(appUser))
        {
            return ServiceResult<AuthResponse>.Unauthorized(
                "Account is temporarily locked due to failed login attempts. Try again later.");
        }

        if (!await _userManager.CheckPasswordAsync(appUser, request.Password))
        {
            await _userManager.AccessFailedAsync(appUser);
            return ServiceResult<AuthResponse>.Unauthorized(InvalidCredentialsMessage);
        }

        // Checked only after a correct password, so account status is not revealed to strangers.
        if (!appUser.DomainUser.IsActive || appUser.DomainUser.IsDeleted)
        {
            return ServiceResult<AuthResponse>.Forbidden("Account is deactivated. Contact an administrator.");
        }

        if (await _userManager.GetAccessFailedCountAsync(appUser) > 0)
        {
            await _userManager.ResetAccessFailedCountAsync(appUser);
        }

        return ServiceResult<AuthResponse>.Ok(BuildAuthResponse(appUser.DomainUser));
    }

    public async Task<ServiceResult<UserSummaryDto>> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService.UserId;
        if (userId is null)
        {
            return ServiceResult<UserSummaryDto>.Unauthorized("Authenticated user identifier claim is required.");
        }

        var user = await _dbContext.DomainUsers
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == userId.Value, cancellationToken);

        if (user is null)
        {
            return ServiceResult<UserSummaryDto>.NotFound("User was not found.");
        }

        return ServiceResult<UserSummaryDto>.Ok(UserSummaryDto.FromEntity(user));
    }

    private AuthResponse BuildAuthResponse(User user)
    {
        var (token, expiresAtUtc) = _tokenGenerator.Generate(user);
        return new AuthResponse
        {
            AccessToken = token,
            ExpiresAtUtc = expiresAtUtc,
            User = UserSummaryDto.FromEntity(user)
        };
    }

    private static string NormalizeEmail(string? email)
        => string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim().ToLowerInvariant();
}
