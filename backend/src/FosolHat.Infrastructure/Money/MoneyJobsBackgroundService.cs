using FosolHat.Application.Money.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FosolHat.Infrastructure.Money;

/// <summary>
/// Once a minute while the API is running: charges delivered orders to the buyers' wallets, books complaint credits,
/// finishes online top-ups whose buyer never came back from bKash or Nagad, issues credit buyers' weekly invoices
/// (from Monday 00:00) and marks invoices paid.
/// The job is idempotent (one charge per delivery), so a delay or a repeated run is harmless.
/// </summary>
public class MoneyJobsBackgroundService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MoneyJobsBackgroundService> _logger;

    public MoneyJobsBackgroundService(IServiceScopeFactory scopeFactory, ILogger<MoneyJobsBackgroundService> logger)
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
            var jobService = scope.ServiceProvider.GetRequiredService<IMoneyJobService>();
            await jobService.ChargeDeliveredOrdersAsync(stoppingToken);
            await jobService.CreditComplaintsAsync(stoppingToken);

            var topUpJobService = scope.ServiceProvider.GetRequiredService<IOnlineTopUpJobService>();
            await topUpJobService.CheckPendingTopUpsAsync(stoppingToken);

            var invoiceJobService = scope.ServiceProvider.GetRequiredService<IInvoiceJobService>();
            await invoiceJobService.IssueWeeklyInvoicesAsync(stoppingToken);
            await invoiceJobService.MarkPaidInvoicesAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is shutting down: not an error.
        }
        catch (Exception exception)
        {
            // Log and keep going: one failed run must not stop the job.
            _logger.LogError(exception, "Money job failed; it will run again in {IntervalSeconds} seconds", Interval.TotalSeconds);
        }
    }
}
