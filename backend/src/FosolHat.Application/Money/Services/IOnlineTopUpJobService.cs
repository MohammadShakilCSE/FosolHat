namespace FosolHat.Application.Money.Services;

/// <summary>Finishes online top-ups whose buyer never came back to our website (closed the browser, lost connection).</summary>
public interface IOnlineTopUpJobService
{
    /// <summary>
    /// Asks the provider about every top-up that has been pending for more than 5 minutes. Paid ones are booked;
    /// ones still pending after 2 hours are marked failed ("expired"). Returns how many top-ups changed.
    /// </summary>
    Task<int> CheckPendingTopUpsAsync(CancellationToken cancellationToken);
}
