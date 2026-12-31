using EventManagement.Application.Abstractions;
using EventManagement.Authorization;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Options;
using EventManagement.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace EventManagement.Extensions;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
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
                    OnTokenValidated = ValidateUserStateAsync,
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        await WriteProblemAsync(
                            context.HttpContext,
                            StatusCodes.Status401Unauthorized,
                            AuthConstants.Errors.ChallengeUnauthorized);
                    },
                    OnForbidden = context => WriteProblemAsync(
                        context.HttpContext,
                        StatusCodes.Status403Forbidden,
                        AuthConstants.Errors.Forbidden)
                };
            });

        return services;
    }

    public static IServiceCollection AddAppAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy(AuthorizationPolicies.RequireAdmin, policy =>
                policy.RequireRole(nameof(UserRole.Admin)));

            options.AddPolicy(AuthorizationPolicies.RequireEventManager, policy =>
                policy.RequireRole(nameof(UserRole.Admin), nameof(UserRole.Organizer)));
        });

        return services;
    }

    private static async Task ValidateUserStateAsync(TokenValidatedContext context)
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
    }

    private static Task WriteProblemAsync(HttpContext httpContext, int statusCode, string detail)
    {
        if (httpContext.Response.HasStarted)
        {
            return Task.CompletedTask;
        }

        httpContext.Response.StatusCode = statusCode;
        var problemDetailsService = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        return problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = statusCode,
                Detail = detail
            }
        }).AsTask();
    }
}
