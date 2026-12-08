using FosolHat.Application.Common.Settings;
using FosolHat.Application.Cycles;
using FosolHat.Application.Cycles.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FosolHat.Infrastructure.Cycles;

/// <summary>
/// Runs the cycle jobs once a minute while the API is running: lock cycles past their cut-off, then open new ones.
/// Each switch can be turned off at runtime ("cycles.auto_lock_enabled", "cycles.auto_open_enabled").
/// The jobs are idempotent, so a minute's delay or a repeated run is harmless.
/// </summary>
public class CycleJobsBackgroundService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CycleJobsBackgroundService> _logger;

    public CycleJobsBackgroundService(IServiceScopeFactory scopeFactory, ILogger<CycleJobsBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        // Run once at startup, then every minute.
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
            // So every run gets its own scope, like a request would.
            using var scope = _scopeFactory.CreateScope();
            var jobService = scope.ServiceProvider.GetRequiredService<ICycleJobService>();
            var appSettings = scope.ServiceProvider.GetRequiredService<IAppSettings>();

            if (await appSettings.GetAsync(CyclesRuntimeSettings.AutoLockEnabled, stoppingToken))
            {
                await jobService.LockDueCyclesAsync(stoppingToken);
            }

            if (await appSettings.GetAsync(CyclesRuntimeSettings.AutoOpenEnabled, stoppingToken))
            {
                await jobService.OpenDueCyclesAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is shutting down: not an error.
        }
        catch (Exception exception)
        {
            // Log and keep going: one failed run (e.g. the database restarting) must not stop the jobs for good.
            _logger.LogError(exception, "Cycle jobs failed; they will run again in {IntervalSeconds} seconds", Interval.TotalSeconds);
        }
    }
}
