using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Auth;
using EventManagement.Application.DTOs.Users;
using EventManagement.Application.Exceptions;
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

    public async Task<AuthResponse> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        var fullName = request.FullName?.Trim() ?? string.Empty;
        var email = NormalizeEmail(request.Email);
        var phone = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();

        ValidateRegistration(fullName, email, request.Password, request.ConfirmPassword);

        if (await EmailExistsAsync(email, cancellationToken))
        {
            throw new ConflictException("An account with this email already exists.");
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
                throw ToValidationException(result);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            // Two concurrent registrations with the same email: the unique index is the final safeguard.
            await transaction.RollbackAsync(cancellationToken);
            throw new ConflictException("An account with this email already exists.");
        }

        _logger.LogInformation("Registered new attendee account {UserId}", domainUser.Id);
        return BuildAuthResponse(domainUser);
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(request.Password))
        {
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        var normalizedEmail = _userManager.NormalizeEmail(email);
        var appUser = await _userManager.Users
            .Include(u => u.DomainUser)
            .SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (appUser is null)
        {
            // Same message as a wrong password to prevent account enumeration.
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        if (await _userManager.IsLockedOutAsync(appUser))
        {
            throw new UnauthorizedException("Account is temporarily locked due to failed login attempts. Try again later.");
        }

        if (!await _userManager.CheckPasswordAsync(appUser, request.Password))
        {
            await _userManager.AccessFailedAsync(appUser);
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        // Checked only after a correct password, so account status is not revealed to strangers.
        if (!appUser.DomainUser.IsActive || appUser.DomainUser.IsDeleted)
        {
            throw new ForbiddenException("Account is deactivated. Contact an administrator.");
        }

        if (await _userManager.GetAccessFailedCountAsync(appUser) > 0)
        {
            await _userManager.ResetAccessFailedCountAsync(appUser);
        }

        return BuildAuthResponse(appUser.DomainUser);
    }

    public async Task<UserSummaryDto> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService.UserId
            ?? throw new UnauthorizedException("Authenticated user identifier claim is required.");

        var user = await _dbContext.DomainUsers
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User was not found.");

        return UserSummaryDto.FromEntity(user);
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

    private static void ValidateRegistration(string fullName, string email, string? password, string? confirmPassword)
    {
        var errors = new Dictionary<string, string[]>();

        if (fullName.Length is < 2 or > 150)
        {
            errors[nameof(RegisterRequest.FullName)] = ["Full name must be between 2 and 150 characters."];
        }

        if (string.IsNullOrEmpty(email))
        {
            errors[nameof(RegisterRequest.Email)] = ["Email is required."];
        }

        if (string.IsNullOrEmpty(password))
        {
            errors[nameof(RegisterRequest.Password)] = ["Password is required."];
        }
        else if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
        {
            errors[nameof(RegisterRequest.ConfirmPassword)] = ["Password and confirmation password do not match."];
        }

        if (errors.Count > 0)
        {
            throw new BusinessValidationException(errors);
        }
    }

    private static BusinessValidationException ToValidationException(IdentityResult result)
    {
        var errors = result.Errors
            .GroupBy(e => e.Code.StartsWith("Password", StringComparison.Ordinal)
                ? nameof(RegisterRequest.Password)
                : e.Code.Contains("Email", StringComparison.Ordinal) || e.Code.Contains("UserName", StringComparison.Ordinal)
                    ? nameof(RegisterRequest.Email)
                    : "General")
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());

        return new BusinessValidationException(errors);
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
