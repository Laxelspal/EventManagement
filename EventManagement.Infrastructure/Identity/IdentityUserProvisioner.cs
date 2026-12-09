using AutoMapper;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Users;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Inputs;
using EventManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Identity;

/// Handles transactional provisioning of domain User + Identity ApplicationUser accounts and phone number synchronization.
public sealed class IdentityUserProvisioner : IIdentityUserProvisioner
{
    private const string DuplicateEmailMessage = "An account with this email already exists.";

    private readonly AppDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<IdentityUserProvisioner> _logger;
    private readonly IMapper _mapper;

    public IdentityUserProvisioner(
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        ILogger<IdentityUserProvisioner> logger,
        IMapper mapper)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _logger = logger;
        _mapper = mapper;
    }

    public async Task<ServiceResult<User>> CreateUserAsync(
        CreateIdentityUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var fullName = request.FullName?.Trim() ?? string.Empty;
        var email = NormalizeEmail(request.Email);
        var phone = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();

        var validationError = Validate(fullName, email, request.Password, request.ConfirmPassword);
        if (validationError is not null)
        {
            return ServiceResult<User>.BadRequest(validationError);
        }

        if (await EmailExistsAsync(email, cancellationToken))
        {
            return ServiceResult<User>.Conflict(DuplicateEmailMessage);
        }

        var input = _mapper.Map<CreateUserInput>(request);
        input.FullName = fullName;
        input.Email = email;
        input.PhoneNumber = phone;

        var domainUser = _mapper.Map<User>(input);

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
            await transaction.RollbackAsync(cancellationToken);
            return ServiceResult<User>.Conflict(DuplicateEmailMessage);
        }

        _logger.LogInformation("Provisioned {Role} account {UserId}", domainUser.Role, domainUser.Id);
        return ServiceResult<User>.Created(domainUser);
    }

    public async Task SyncPhoneNumberAsync(
        Guid domainUserId,
        string? phoneNumber,
        CancellationToken cancellationToken = default)
    {
        var appUser = await _userManager.Users
            .SingleOrDefaultAsync(u => u.DomainUserId == domainUserId, cancellationToken);

        if (appUser is null || string.Equals(appUser.PhoneNumber, phoneNumber, StringComparison.Ordinal))
        {
            return;
        }

        appUser.PhoneNumber = phoneNumber;
        await _userManager.UpdateAsync(appUser);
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

    private static string? Validate(string fullName, string email, string? password, string? confirmPassword)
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

    private static ServiceResult<User> MapIdentityFailure(IdentityResult result)
    {
        var isDuplicate = result.Errors.Any(e =>
            string.Equals(e.Code, "DuplicateEmail", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(e.Code, "DuplicateUserName", StringComparison.OrdinalIgnoreCase));

        if (isDuplicate)
        {
            return ServiceResult<User>.Conflict(DuplicateEmailMessage);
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

        return ServiceResult<User>.BadRequest(errorMessage);
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        if (ex.InnerException is SqlException sqlException)
        {
            return sqlException.Number is 2601 or 2627;
        }

        return ex.InnerException?.Message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static string NormalizeEmail(string? email)
        => string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim().ToLowerInvariant();
}
