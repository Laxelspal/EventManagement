using System.Security.Claims;
using System.Text.Encodings.Web;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Identity;
using EventManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using EventManagement.Infrastructure.Persistence.Interceptors;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EventManagement.Tests.TestInfrastructure;

public sealed class CustomWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AuthScheme = "TestAuth";
    public const string UserIdHeader = "X-Test-UserId";
    public const string RoleHeader = "X-Test-Role";

    private readonly string _connectionString;
    private readonly SqliteConnection _keeperConnection;
    private readonly string _webRootPath;

    public CustomWebApplicationFactory()
    {
        _connectionString = $"Data Source=EventMgmtTest_{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        _keeperConnection = new SqliteConnection(_connectionString);
        _webRootPath = Path.Combine(Path.GetTempPath(), $"EventMgmtTestWebRoot_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_webRootPath);
    }

    public Guid AdminId { get; } = Guid.CreateVersion7();
    public Guid OrganizerAId { get; } = Guid.CreateVersion7();
    public Guid OrganizerBId { get; } = Guid.CreateVersion7();
    public Guid AttendeeId { get; } = Guid.CreateVersion7();

    public async Task InitializeAsync()
    {
        await _keeperConnection.OpenAsync();
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();

        if (!await db.DomainUsers.AnyAsync())
        {
            db.DomainUsers.AddRange(
                new User { Id = AdminId, FullName = "System Admin", Email = "admin@test.local", Role = UserRole.Admin },
                new User { Id = OrganizerAId, FullName = "Organizer Alpha", Email = "org-a@test.local", Role = UserRole.Organizer },
                new User { Id = OrganizerBId, FullName = "Organizer Beta", Email = "org-b@test.local", Role = UserRole.Organizer },
                new User { Id = AttendeeId, FullName = "Attendee User", Email = "attendee@test.local", Role = UserRole.Attendee });

            await db.SaveChangesAsync();
        }
    }

    public new async Task DisposeAsync()
    {
        await _keeperConnection.DisposeAsync();
        await base.DisposeAsync();
        if (Directory.Exists(_webRootPath))
        {
            try
            {
                Directory.Delete(_webRootPath, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    public HttpClient CreateClientAs(UserRole? role, Guid? userId = null)
    {
        var client = CreateClient();
        if (role is null)
        {
            return client;
        }

        var resolvedUserId = userId ?? role.Value switch
        {
            UserRole.Admin => AdminId,
            UserRole.Organizer => OrganizerAId,
            UserRole.Attendee => AttendeeId,
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };

        client.DefaultRequestHeaders.Add(UserIdHeader, resolvedUserId.ToString());
        client.DefaultRequestHeaders.Add(RoleHeader, role.Value.ToString());
        return client;
    }

    public const string TestPassword = "Passw0rd!Strong";

    /// <summary>Creates an Identity login (email/password) for an already-seeded domain user.</summary>
    public async Task CreateLoginAsync(Guid domainUserId, string password = TestPassword)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await db.DomainUsers.SingleAsync(u => u.Id == domainUserId);

        var result = await userManager.CreateAsync(
            new ApplicationUser { UserName = user.Email, Email = user.Email, DomainUserId = user.Id },
            password);

        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }

    public async Task SetUserActiveAsync(Guid domainUserId, bool isActive)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.DomainUsers.SingleAsync(u => u.Id == domainUserId);
        user.IsActive = isActive;
        await db.SaveChangesAsync();
    }

    public HttpClient CreateBearerClient(string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    public async Task SeedRegistrationAsync(Guid eventId, Guid userId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Registrations.Add(new Registration
        {
            EventId = eventId,
            UserId = userId,
            TicketCode = $"TKT-{Guid.NewGuid():N}"[..16],
            UnitPrice = 25m,
            Status = RegistrationStatus.Confirmed
        });
        await db.SaveChangesAsync();
    }

    public const string TestJwtSecretKey = "test-only-signing-key-0123456789-abcdefghijklmnopqrstuvwxyz-ABCDEFG";
    private const string PolicyScheme = "TestOrJwt";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseWebRoot(_webRootPath);
        builder.UseSetting("Jwt:Issuer", "EventManagement");
        builder.UseSetting("Jwt:Audience", "EventManagementClient");
        builder.UseSetting("Jwt:SecretKey", TestJwtSecretKey);
        builder.UseSetting("Jwt:AccessTokenMinutes", "60");

        builder.ConfigureServices(services =>
        {
            // EF Core 10 stores provider configuration in IDbContextOptionsConfiguration<T>;
            // both registrations must be removed or SqlServer and Sqlite end up registered together.
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>((sp, options) =>
            {
                options.UseSqlite(_connectionString);
                options.AddInterceptors(sp.GetRequiredService<AuditableEntitySaveChangesInterceptor>());
            });

            // Requests with a Bearer token use the real JWT pipeline; others use header-based test auth.
            services.AddAuthentication(options =>
                {
                    options.DefaultScheme = PolicyScheme;
                    options.DefaultAuthenticateScheme = PolicyScheme;
                    options.DefaultChallengeScheme = PolicyScheme;
                    options.DefaultForbidScheme = PolicyScheme;
                })
                .AddPolicyScheme(PolicyScheme, PolicyScheme, options =>
                {
                    options.ForwardDefaultSelector = context =>
                    {
                        var authorization = context.Request.Headers.Authorization.ToString();
                        return authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                            ? JwtBearerDefaults.AuthenticationScheme
                            : AuthScheme;
                    };
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(AuthScheme, _ => { });
        });
    }

    private sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(UserIdHeader, out var userIdValues) ||
                !Request.Headers.TryGetValue(RoleHeader, out var roleValues))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userIdValues.ToString()),
                new Claim(ClaimTypes.Role, roleValues.ToString())
            };

            var identity = new ClaimsIdentity(claims, AuthScheme);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, AuthScheme);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
