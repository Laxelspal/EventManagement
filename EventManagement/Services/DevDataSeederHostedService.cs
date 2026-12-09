using System.Diagnostics;
using EventManagement.Infrastructure.Persistence.Seed;

namespace EventManagement.Services;

public sealed class DevDataSeederHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DevDataSeederHostedService> _logger;

    public DevDataSeederHostedService(
        IServiceScopeFactory scopeFactory,
        ILogger<DevDataSeederHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Yield immediately so Kestrel/IIS Express finishes binding ports before any DB work starts.
        await Task.Yield();

        var stopwatch = Stopwatch.StartNew();
        using var scope = _scopeFactory.CreateScope();

        try
        {
            var seeder = scope.ServiceProvider.GetRequiredService<DevDataSeeder>();
            await seeder.SeedAsync(stoppingToken);
            _logger.LogInformation(
                "Development data seeding check completed in {ElapsedMs} ms.",
                stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Development data seeding cancelled during application shutdown.");
        }
        catch (Exception ex)
        {
            // Seeding must never prevent the API from running (e.g. database not migrated yet).
            _logger.LogError(
                ex,
                "Development data seeding failed after {ElapsedMs} ms. Run 'dotnet ef database update' and restart.",
                stopwatch.ElapsedMilliseconds);
        }
    }
}
