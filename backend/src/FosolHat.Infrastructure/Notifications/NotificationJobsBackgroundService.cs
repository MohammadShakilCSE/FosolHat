using FosolHat.Application.Notifications.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FosolHat.Infrastructure.Notifications;

/// <summary>
/// Once a minute while the API is running: queues the SMS about deliveries and complaints, then sends the messages that are due.
/// Each message has a dedupe key, so a delay or a repeated run never sends a message twice.
/// </summary>
public class NotificationJobsBackgroundService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationJobsBackgroundService> _logger;

    public NotificationJobsBackgroundService(IServiceScopeFactory scopeFactory, ILogger<NotificationJobsBackgroundService> logger)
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
            var jobService = scope.ServiceProvider.GetRequiredService<INotificationJobService>();
            await jobService.QueueTruckLeftMessagesAsync(stoppingToken);
            await jobService.QueueDeliveryMessagesAsync(stoppingToken);
            await jobService.QueueComplaintMessagesAsync(stoppingToken);
            await jobService.QueueOrderOnHoldMessagesAsync(stoppingToken);
            await jobService.QueueInvoiceMessagesAsync(stoppingToken);
            await jobService.QueueOrderMessagesAsync(stoppingToken);
            await jobService.QueuePaymentMessagesAsync(stoppingToken);
            await jobService.SendDueMessagesAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is shutting down: not an error.
        }
        catch (Exception exception)
        {
            // Log and keep going: one failed run must not stop the job.
            _logger.LogError(exception, "Notification job failed; it will run again in {IntervalSeconds} seconds", Interval.TotalSeconds);
        }
    }
}
