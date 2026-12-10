namespace FosolHat.Application.Common;

/// <summary>
/// What farmers earned from their harvest, for business areas other than Supply (Money: farmer payouts).
/// Implemented by the Supply area in Infrastructure.
/// </summary>
public interface IFarmerEarningsLookup
{
    /// <summary>
    /// Every farmer with weighed harvest in the cycle and what they earned (grade A with its premium, grade B; rejects
    /// earn nothing; corrected weighings count once), ordered by hub and name.
    /// </summary>
    Task<List<FarmerEarningInfo>> ListForCycleAsync(Guid cycleId, CancellationToken cancellationToken);
}

/// <summary>One farmer's earnings for a cycle.</summary>
/// <param name="FarmerId">Farmer id.</param>
/// <param name="Name">The farmer's name.</param>
/// <param name="PhoneNumber">The farmer's phone number.</param>
/// <param name="BkashNumber">For payouts; null = paid in cash.</param>
/// <param name="HubName">The hub the harvest was brought to.</param>
/// <param name="Amount">What they earned (BDT).</param>
public record FarmerEarningInfo(Guid FarmerId, string Name, string PhoneNumber, string? BkashNumber, string HubName, decimal Amount);
