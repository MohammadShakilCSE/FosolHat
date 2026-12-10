using FosolHat.Application.Ordering.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FosolHat.Infrastructure.Ordering;

/// <summary>
/// Once a minute while the API is running: fills in each open week's orders from the standing orders,
/// then locks the orders past their cycle's cut-off.
/// The job is idempotent, so a minute's delay or a repeated run is harmless.
/// </summary>
public class OrderJobsBackgroundService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrderJobsBackgroundService> _logger;

    public OrderJobsBackgroundService(IServiceScopeFactory scopeFactory, ILogger<OrderJobsBackgroundService> logger)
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
            using var scope = _scopeFactory.CreateScope();
            var jobService = scope.ServiceProvider.GetRequiredService<IOrderJobService>();
            await jobService.CreateOrdersFromStandingOrdersAsync(stoppingToken);
            await jobService.CreateOrdersFromFarmBoxesAsync(stoppingToken);
            await jobService.LockDueOrdersAsync(stoppingToken);
            await jobService.ReleaseHeldOrdersAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is shutting down: not an error.
        }
        catch (Exception exception)
        {
            // Log and keep going: one failed run (e.g. a buyer saved the same order at that moment) must not stop the job.
            _logger.LogError(exception, "Order job failed; it will run again in {IntervalSeconds} seconds", Interval.TotalSeconds);
        }
    }
}
