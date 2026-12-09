using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Persistence.Seed;

/// <summary>
/// Development-only seeding of one account per role. Idempotent: existing emails are skipped.
/// The password is read from configuration (User Secrets key "Seed:DefaultPassword"), never hardcoded.
/// </summary>
public sealed class DevDataSeeder
{
    private static readonly (string Email, string FullName, UserRole Role)[] Accounts =
    [
        ("admin@eventms.local", "System Admin", UserRole.Admin),
        ("organizer@eventms.local", "Demo Organizer", UserRole.Organizer),
        ("attendee@eventms.local", "Demo Attendee", UserRole.Attendee)
    ];

    private readonly AppDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DevDataSeeder> _logger;

    public DevDataSeeder(
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger<DevDataSeeder> logger)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var password = _configuration["Seed:DefaultPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            _logger.LogWarning(
                "Skipping dev account seeding: 'Seed:DefaultPassword' is not configured. " +
                "Set it with: dotnet user-secrets set \"Seed:DefaultPassword\" \"<strong password>\"");
            return;
        }

        var emails = Accounts.Select(a => a.Email).ToArray();
        var existingEmails = await _dbContext.DomainUsers
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => emails.Contains(u.Email))
            .Select(u => u.Email)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);

        if (existingEmails.Count == Accounts.Length)
        {
            return;
        }

        foreach (var (email, fullName, role) in Accounts)
        {
            if (existingEmails.Contains(email))
            {
                continue;
            }

            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

            var domainUser = new User { FullName = fullName, Email = email, Role = role, IsActive = true };
            _dbContext.DomainUsers.Add(domainUser);
            await _dbContext.SaveChangesAsync(cancellationToken);

            var result = await _userManager.CreateAsync(
                new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DomainUserId = domainUser.Id },
                password);

            if (!result.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                _logger.LogError(
                    "Failed to seed {Email}: {Errors}",
                    email,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
                continue;
            }

            await transaction.CommitAsync(cancellationToken);
            _logger.LogInformation("Seeded {Role} account {Email}", role, email);
        }
    }
}
