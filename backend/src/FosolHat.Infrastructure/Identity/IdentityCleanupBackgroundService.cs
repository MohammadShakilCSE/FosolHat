using FosolHat.Application.Identity.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FosolHat.Infrastructure.Identity;

/// <summary>
/// Once an hour while the API is running: deletes old SMS login codes and long-expired refresh tokens
/// (<see cref="IIdentityCleanupService"/>). Each run deletes only what is old enough, so a missed or repeated run is harmless.
/// </summary>
public class IdentityCleanupBackgroundService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<IdentityCleanupBackgroundService> _logger;

    public IdentityCleanupBackgroundService(IServiceScopeFactory scopeFactory, ILogger<IdentityCleanupBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        // Run once at startup, then every hour.
        do
        {
            await RunOnceAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            // A background service lives for the whole app, but DbContext and services are per request (scoped).
            using var scope = _scopeFactory.CreateScope();
            var cleanupService = scope.ServiceProvider.GetRequiredService<IIdentityCleanupService>();
            await cleanupService.CleanUpAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is shutting down: not an error.
        }
        catch (Exception exception)
        {
            // Log and keep going: the next run deletes whatever this one missed.
            _logger.LogError(exception, "Identity cleanup failed; it will run again in {IntervalMinutes} minutes", Interval.TotalMinutes);
        }
    }
}
