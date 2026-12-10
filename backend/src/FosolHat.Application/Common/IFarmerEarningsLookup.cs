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

    /// <summary>
    /// What was bought from farmers in the cycle, per product: the weighed quantity by grade and what the farmers earned
    /// for it (same rules as <see cref="ListForCycleAsync"/>). Products with no weighing are left out.
    /// </summary>
    Task<List<ProductPurchaseInfo>> ListPurchasesByProductAsync(Guid cycleId, CancellationToken cancellationToken);
}

/// <summary>What was bought from farmers of one product in a cycle.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="GradeAQuantity">Weighed as grade A.</param>
/// <param name="GradeBQuantity">Weighed as grade B.</param>
/// <param name="RejectedQuantity">Weighed and rejected (not paid).</param>
/// <param name="Amount">What the farmers earned for it (BDT).</param>
public record ProductPurchaseInfo(
    Guid ProductId,
    string NameBn,
    string NameEn,
    string Unit,
    decimal GradeAQuantity,
    decimal GradeBQuantity,
    decimal RejectedQuantity,
    decimal Amount);

/// <summary>One farmer's earnings for a cycle.</summary>
/// <param name="FarmerId">Farmer id.</param>
/// <param name="Name">The farmer's name.</param>
/// <param name="PhoneNumber">The farmer's phone number.</param>
/// <param name="BkashNumber">For payouts; null = paid in cash.</param>
/// <param name="HubName">The hub the harvest was brought to.</param>
/// <param name="Amount">What they earned (BDT).</param>
public record FarmerEarningInfo(Guid FarmerId, string Name, string PhoneNumber, string? BkashNumber, string HubName, decimal Amount);
