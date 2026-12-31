using EventManagement.Application.Abstractions;
using EventManagement.Options;
using EventManagement.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace EventManagement.Extensions;

public static class WebApiExtensions
{
    public static IServiceCollection AddWebApiServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        if (environment.IsDevelopment())
        {
            services.AddHostedService<DevDataSeederHostedService>();
        }

        var allowedOrigins = configuration
            .GetSection(CorsOptions.SectionName)
            .Get<CorsOptions>()?.AllowedOrigins ?? [];

        services.AddCors(options =>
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

        services.AddControllers();
        services.AddProblemDetails();
        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var errors = context.ModelState
                    .Where(kvp => kvp.Value?.Errors.Count > 0)
                    .Select(kvp =>
                    {
                        var messages = kvp.Value!.Errors
                            .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage)
                                ? AppConstants.DefaultValidationFieldError
                                : e.ErrorMessage);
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

        return services;
    }
}
