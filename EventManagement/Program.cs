using System.Text;
using EventManagement.Application;
using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Common;
using EventManagement.Authorization;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Middleware;
using EventManagement.Options;
using EventManagement.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddSingleton<IEventImageStorage, LocalEventImageStorage>();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddHostedService<DevDataSeederHostedService>();
}

// ---------- JWT authentication ----------
// Settings are validated at startup (fail fast on a missing/short key) and applied lazily,
// so configuration from User Secrets, environment variables or test hosts is honoured.
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((options, jwtOptionsAccessor) =>
    {
        var jwt = jwtOptionsAccessor.Value;

        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RequireExpirationTime = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey)),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = "sub",
            RoleClaimType = JwtTokenGenerator.RoleClaim,
            ClockSkew = TimeSpan.FromMinutes(1)
        };

        options.Events = new JwtBearerEvents
        {
            // Reject tokens of users deactivated, deleted, or whose role changed after token issuance.
            OnTokenValidated = async context =>
            {
                var rawId = context.Principal?.FindFirst(JwtTokenGenerator.DomainUserIdClaim)?.Value;
                if (!Guid.TryParse(rawId, out var userId))
                {
                    context.Fail("Token does not contain a valid user identifier.");
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var userState = await db.DomainUsers
                    .AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => new { u.IsActive, u.Role })
                    .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

                if (userState is null || !userState.IsActive)
                {
                    context.Fail("User account is inactive or no longer exists.");
                    return;
                }

                var tokenRole = context.Principal?.FindFirst(JwtTokenGenerator.RoleClaim)?.Value;
                if (!string.Equals(tokenRole, userState.Role.ToString(), StringComparison.Ordinal))
                {
                    context.Fail("User role has changed. Please sign in again.");
                }
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                await WriteErrorResponseAsync(
                    context.HttpContext,
                    StatusCodes.Status401Unauthorized,
                    "Authentication is required. Provide a valid, unexpired Bearer token.");
            },
            OnForbidden = context => WriteErrorResponseAsync(
                context.HttpContext,
                StatusCodes.Status403Forbidden,
                "You do not have permission to perform this action.")
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AuthorizationPolicies.RequireAdmin, policy =>
        policy.RequireRole(nameof(UserRole.Admin)));

    options.AddPolicy(AuthorizationPolicies.RequireEventManager, policy =>
        policy.RequireRole(nameof(UserRole.Admin), nameof(UserRole.Organizer)));
});

// ---------- CORS ----------
var allowedOrigins = builder.Configuration
    .GetSection(CorsOptions.SectionName)
    .Get<CorsOptions>()?.AllowedOrigins ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsOptions.PolicyName, policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

builder.Services.AddControllers();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(kvp => kvp.Value?.Errors.Count > 0)
            .Select(kvp =>
            {
                var messages = kvp.Value!.Errors
                    .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Invalid value." : e.ErrorMessage);
                return string.IsNullOrWhiteSpace(kvp.Key)
                    ? string.Join(" ", messages)
                    : $"{kvp.Key}: {string.Join(" ", messages)}";
            });

        var errorMessage = string.Join("; ", errors);
        if (string.IsNullOrWhiteSpace(errorMessage))
        {
            errorMessage = "One or more validation errors occurred.";
        }

        return new BadRequestObjectResult(ApiResponse<object>.Fail(errorMessage));
    };
});

// ---------- OpenAPI with Bearer security ----------
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Paste the accessToken returned by POST /api/auth/login."
        };

        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });

        return Task.CompletedTask;
    });
});

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "v1");
        options.EnablePersistAuthorization();
    });
    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}

app.UseHttpsRedirection();

var webRootPath = string.IsNullOrWhiteSpace(app.Environment.WebRootPath)
    ? Path.Combine(app.Environment.ContentRootPath, "wwwroot")
    : app.Environment.WebRootPath;
Directory.CreateDirectory(Path.Combine(webRootPath, "uploads", "events"));
if (string.IsNullOrWhiteSpace(app.Environment.WebRootPath))
{
    app.Environment.WebRootPath = webRootPath;
    app.Environment.WebRootFileProvider = new PhysicalFileProvider(webRootPath);
}

app.UseStaticFiles();

app.UseCors(CorsOptions.PolicyName);

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

static Task WriteErrorResponseAsync(HttpContext httpContext, int statusCode, string error)
{
    if (httpContext.Response.HasStarted)
    {
        return Task.CompletedTask;
    }

    httpContext.Response.StatusCode = statusCode;
    return httpContext.Response.WriteAsJsonAsync(ApiResponse<object>.Fail(error));
}

public partial class Program { }
