using EventManagement.Infrastructure.Persistence.Seed;
using System.Diagnostics;

namespace EventManagement.Services;

public sealed class DevDataSeederHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<DevDataSeederHostedService> logger) : BackgroundService
{

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Yield immediately so Kestrel/IIS Express finishes binding ports before any DB work starts.
        await Task.Yield();

        var stopwatch = Stopwatch.StartNew();
        using var scope = scopeFactory.CreateScope();

        try
        {
            var seeder = scope.ServiceProvider.GetRequiredService<DevDataSeeder>();
            await seeder.SeedAsync(stoppingToken);
            logger.LogInformation(
                "Development data seeding check completed in {ElapsedMs} ms.",
                stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Development data seeding cancelled during application shutdown.");
        }
        catch (Exception ex)
        {
            // Seeding must never prevent the API from running (e.g. database not migrated yet).
            logger.LogError(
                ex,
                "Development data seeding failed after {ElapsedMs} ms. Run 'dotnet ef database update' and restart.",
                stopwatch.ElapsedMilliseconds);
        }
    }
}
