using EventManagement.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EventManagement.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<IUserService, UserService>();

        return services;
    }
}
