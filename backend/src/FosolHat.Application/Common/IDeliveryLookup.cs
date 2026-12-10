namespace FosolHat.Application.Common;

/// <summary>
/// Read-only facts about deliveries, for business areas other than Fulfillment (Money: what to charge buyers).
/// Implemented by the Fulfillment area in Infrastructure.
/// </summary>
public interface IDeliveryLookup
{
    /// <summary>Deliveries handed over at or after <paramref name="deliveredSince"/>, oldest first.</summary>
    Task<List<DeliveredOrderInfo>> ListDeliveredAsync(DateTimeOffset deliveredSince, CancellationToken cancellationToken);
}

/// <summary>A delivered order, as other business areas see it.</summary>
/// <param name="DeliveryId">Delivery id.</param>
/// <param name="OrderId">The order.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="DeliveredTotal">What the buyer pays for what they accepted (BDT).</param>
/// <param name="DeliveredAt">When it was handed over (UTC).</param>
public record DeliveredOrderInfo(Guid DeliveryId, Guid OrderId, Guid OrganizationId, decimal DeliveredTotal, DateTimeOffset DeliveredAt);
