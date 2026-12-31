using EventManagement.Authorization;
using Microsoft.OpenApi;

namespace EventManagement.Extensions;

public static class OpenApiExtensions
{
    public static IServiceCollection AddOpenApiWithJwt(this IServiceCollection services)
    {
        services.AddOpenApi(options =>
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

        return services;
    }

    public static WebApplication UseDevelopmentOpenApi(this WebApplication app)
    {
        app.MapOpenApi();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint(AppConstants.OpenApiDocumentEndpoint, AppConstants.OpenApiDocumentName);
            options.EnablePersistAuthorization();
        });
        app.MapGet(AppConstants.RootRoute, () => Results.Redirect(AppConstants.SwaggerRoute)).ExcludeFromDescription();

        return app;
    }
}
