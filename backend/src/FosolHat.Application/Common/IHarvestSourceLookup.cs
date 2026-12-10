namespace FosolHat.Application.Common;

/// <summary>
/// Where produce came from, for business areas other than Supply (Fulfillment: tracing a delivered product back to
/// the farmers who brought it to the hub). Implemented by the Supply area in Infrastructure.
/// </summary>
public interface IHarvestSourceLookup
{
    /// <summary>
    /// The farmers who brought these products to the hub in the cycle, with what was accepted from them (grade A and B;
    /// rejects and corrected weighings don't count). Farmers whose produce was all rejected are left out.
    /// Ordered by product, then by quantity, largest first.
    /// </summary>
    Task<List<HarvestSourceInfo>> ListSourcesAsync(
        Guid cycleId, Guid hubId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);
}

/// <summary>One farmer's accepted harvest of one product at a hub in a cycle.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="AllocationId">The farmer's allocation (needed to open the harvest photo).</param>
/// <param name="FarmerId">The farmer.</param>
/// <param name="FarmerName">The farmer's name.</param>
/// <param name="FarmerPhone">The farmer's phone number.</param>
/// <param name="Village">The farmer's village.</param>
/// <param name="GradeAQuantity">Accepted as grade A.</param>
/// <param name="GradeBQuantity">Accepted as grade B.</param>
/// <param name="LastWeighedAt">When the latest weighing that counts was logged (UTC).</param>
/// <param name="PhotoHarvestLogId">A weighing that counts and has a photo of the produce (the latest), or null.</param>
public record HarvestSourceInfo(
    Guid ProductId,
    Guid AllocationId,
    Guid FarmerId,
    string FarmerName,
    string FarmerPhone,
    string Village,
    decimal GradeAQuantity,
    decimal GradeBQuantity,
    DateTimeOffset LastWeighedAt,
    Guid? PhotoHarvestLogId);
