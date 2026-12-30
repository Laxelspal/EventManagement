using CloudinaryDotNet;
using EventManagement.Application.Abstractions;
using EventManagement.Infrastructure.Identity;
using EventManagement.Infrastructure.Options;
using EventManagement.Infrastructure.Storage;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Infrastructure.Persistence.Interceptors;
using EventManagement.Infrastructure.Persistence.Repositories;
using EventManagement.Infrastructure.Persistence.Seed;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EventManagement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

        services.AddScoped<AuditableEntitySaveChangesInterceptor>();

        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            options.UseSqlServer(
                connectionString,
                sql => sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName));

            options.AddInterceptors(sp.GetRequiredService<AuditableEntitySaveChangesInterceptor>());
        });

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddScoped<IAttendanceRepository, AttendanceRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IDashboardRepository, DashboardRepository>();
        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IRegistrationRepository, RegistrationRepository>();
        services.AddScoped<IUserRepository, UserRepository>();

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;

                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();

        services.AddScoped<IIdentityUserProvisioner, IdentityUserProvisioner>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<DevDataSeeder>();

        services.AddOptions<CloudinaryOptions>()
            .Bind(configuration.GetSection(CloudinaryConstants.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.CloudName)
                    && !string.IsNullOrWhiteSpace(options.ApiKey)
                    && !string.IsNullOrWhiteSpace(options.ApiSecret),
                CloudinaryConstants.Errors.IncompleteConfiguration);

        services.AddSingleton(sp =>
        {
            CloudinaryOptions options = sp.GetRequiredService<IOptions<CloudinaryOptions>>().Value;
            Account account = new(options.CloudName, options.ApiKey, options.ApiSecret);
            return new Cloudinary(account)
            {
                Api = { Secure = true }
            };
        });

        services.AddSingleton<IEventImageStorage, CloudinaryEventImageStorage>();

        return services;
    }
}
