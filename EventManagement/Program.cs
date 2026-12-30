using EventManagement;
using EventManagement.Application;
using EventManagement.Application.Abstractions;
using EventManagement.Authorization;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Middleware;
using EventManagement.Options;
using EventManagement.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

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
            NameClaimType = AuthConstants.SubjectClaim,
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
                    context.Fail(AuthConstants.Errors.InvalidTokenUserIdentifier);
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
                    context.Fail(AuthConstants.Errors.InactiveOrDeletedAccount);
                    return;
                }

                var tokenRole = context.Principal?.FindFirst(JwtTokenGenerator.RoleClaim)?.Value;
                if (!string.Equals(tokenRole, userState.Role.ToString(), StringComparison.Ordinal))
                {
                    context.Fail(AuthConstants.Errors.RoleChanged);
                }
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                await WriteErrorResponseAsync(
                    context.HttpContext,
                    StatusCodes.Status401Unauthorized,
                    AuthConstants.Errors.ChallengeUnauthorized);
            },
            OnForbidden = context => WriteErrorResponseAsync(
                context.HttpContext,
                StatusCodes.Status403Forbidden,
                AuthConstants.Errors.Forbidden)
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
                    .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? AppConstants.DefaultValidationFieldError : e.ErrorMessage);
                return string.IsNullOrWhiteSpace(kvp.Key)
                    ? string.Join(" ", messages)
                    : $"{kvp.Key}: {string.Join(" ", messages)}";
            });

        var errorMessage = string.Join("; ", errors);
        if (string.IsNullOrWhiteSpace(errorMessage))
        {
            errorMessage = AppConstants.DefaultValidationErrorSummary;
        }

        var problemDetails = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = ReasonPhrases.GetReasonPhrase(StatusCodes.Status400BadRequest),
            Detail = errorMessage
        };

        return new BadRequestObjectResult(problemDetails)
        {
            ContentTypes = { "application/problem+json" }
        };
    };
});

// ---------- OpenAPI with Bearer security ----------
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[AuthConstants.BearerScheme] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = AuthConstants.BearerSchemeLower,
            BearerFormat = AuthConstants.JwtFormat,
            Description = AppConstants.OpenApiBearerDescription
        };

        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(AuthConstants.BearerScheme, document)] = []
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
        options.SwaggerEndpoint(AppConstants.OpenApiDocumentEndpoint, AppConstants.OpenApiDocumentName);
        options.EnablePersistAuthorization();
    });
    app.MapGet(AppConstants.RootRoute, () => Results.Redirect(AppConstants.SwaggerRoute)).ExcludeFromDescription();
}

app.UseHttpsRedirection();

var webRootPath = string.IsNullOrWhiteSpace(app.Environment.WebRootPath)
    ? Path.Combine(app.Environment.ContentRootPath, AppConstants.WebRootFolder)
    : app.Environment.WebRootPath;
Directory.CreateDirectory(Path.Combine(webRootPath, AppConstants.UploadsFolder, AppConstants.EventsFolder));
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
    httpContext.Response.ContentType = "application/problem+json";
    return httpContext.Response.WriteAsJsonAsync(new ProblemDetails
    {
        Status = statusCode,
        Title = ReasonPhrases.GetReasonPhrase(statusCode),
        Detail = error
    });
}

public partial class Program { }
