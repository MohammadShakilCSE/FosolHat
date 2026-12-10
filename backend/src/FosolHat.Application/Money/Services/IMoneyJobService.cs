namespace FosolHat.Application.Money.Services;

/// <summary>Money's scheduled work, run every minute by a background service.</summary>
public interface IMoneyJobService
{
    /// <summary>
    /// Charges every delivery handed over in the last 30 days that wasn't charged yet: the buyer's wallet pays the
    /// delivered total. Safe to run again (one charge per delivery). Returns how many deliveries were charged.
    /// </summary>
    Task<int> ChargeDeliveredOrdersAsync(CancellationToken cancellationToken);
}
