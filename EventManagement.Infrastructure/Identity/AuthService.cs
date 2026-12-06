using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Auth;
using EventManagement.Application.DTOs.Users;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Identity;

/// <summary>
/// Registration and login backed by ASP.NET Core Identity (password hashing + lockout).
/// The domain <see cref="User"/> is the single source of truth for role and active status.
/// </summary>
public sealed class AuthService : IAuthService
{
    private const string InvalidCredentialsMessage = "Invalid email or password.";
    private const string DuplicateEmailMessage = "An account with this email already exists.";

    private readonly AppDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtTokenGenerator _tokenGenerator;
    private readonly ICurrentUserService _currentUserService;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IJwtTokenGenerator tokenGenerator,
        ICurrentUserService currentUserService,
        ILogger<AuthService> logger)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _tokenGenerator = tokenGenerator;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<ServiceResult<AuthResponse>> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        var fullName = request.FullName?.Trim() ?? string.Empty;
        var email = NormalizeEmail(request.Email);
        var phone = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();

        var validationError = ValidateRegistration(fullName, email, request.Password, request.ConfirmPassword);
        if (validationError is not null)
        {
            return ServiceResult<AuthResponse>.BadRequest(validationError);
        }

        if (await EmailExistsAsync(email, cancellationToken))
        {
            return ServiceResult<AuthResponse>.Conflict(DuplicateEmailMessage);
        }

        var domainUser = new User
        {
            FullName = fullName,
            Email = email,
            PhoneNumber = phone,
            Role = UserRole.Attendee, // Never taken from the client.
            IsActive = true
        };

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            _dbContext.DomainUsers.Add(domainUser);
            await _dbContext.SaveChangesAsync(cancellationToken);

            var appUser = new ApplicationUser
            {
                UserName = email,
                Email = email,
                PhoneNumber = phone,
                DomainUserId = domainUser.Id
            };

            var result = await _userManager.CreateAsync(appUser, request.Password);
            if (!result.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return MapIdentityFailure(result);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            // Two concurrent registrations with the same email: the unique index is the final safeguard.
            await transaction.RollbackAsync(cancellationToken);
            return ServiceResult<AuthResponse>.Conflict(DuplicateEmailMessage);
        }

        _logger.LogInformation("Registered new attendee account {UserId}", domainUser.Id);
        return ServiceResult<AuthResponse>.Created(BuildAuthResponse(domainUser));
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

    private async Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken)
    {
        if (await _dbContext.DomainUsers.AnyAsync(u => u.Email == email, cancellationToken))
        {
            return true;
        }

        var normalizedEmail = _userManager.NormalizeEmail(email);
        return await _userManager.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
    }

    private static string? ValidateRegistration(string fullName, string email, string? password, string? confirmPassword)
    {
        var errors = new List<string>();

        if (fullName.Length is < 2 or > 150)
        {
            errors.Add("Full name must be between 2 and 150 characters.");
        }

        if (string.IsNullOrEmpty(email))
        {
            errors.Add("Email is required.");
        }

        if (string.IsNullOrEmpty(password))
        {
            errors.Add("Password is required.");
        }
        else if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
        {
            errors.Add("Password and confirmation password do not match.");
        }

        return errors.Count > 0 ? string.Join(" ", errors) : null;
    }

    private static ServiceResult<AuthResponse> MapIdentityFailure(IdentityResult result)
    {
        var isDuplicate = result.Errors.Any(e =>
            string.Equals(e.Code, "DuplicateEmail", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(e.Code, "DuplicateUserName", StringComparison.OrdinalIgnoreCase));

        if (isDuplicate)
        {
            return ServiceResult<AuthResponse>.Conflict(DuplicateEmailMessage);
        }

        var errorMessage = string.Join(
            " ",
            result.Errors
                .Select(e => e.Description)
                .Where(d => !string.IsNullOrWhiteSpace(d))
                .Distinct());

        if (string.IsNullOrWhiteSpace(errorMessage))
        {
            errorMessage = "User registration failed due to validation errors.";
        }

        return ServiceResult<AuthResponse>.BadRequest(errorMessage);
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        if (ex.InnerException is SqlException sqlException)
        {
            return sqlException.Number is 2601 or 2627;
        }

        // SQLite (used by integration tests) reports "UNIQUE constraint failed".
        return ex.InnerException?.Message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static string NormalizeEmail(string? email)
        => string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim().ToLowerInvariant();
}
