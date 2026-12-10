namespace FosolHat.Application.Common;

/// <summary>
/// Read-only facts about deliveries, for business areas other than Fulfillment
/// (Money: what to charge buyers; Notifications: SMS to buyers; Support: what buyers can complain about;
/// Ordering: delivery status on the buyer's orders).
/// Implemented by the Fulfillment area in Infrastructure.
/// </summary>
public interface IDeliveryLookup
{
    /// <summary>Deliveries handed over at or after <paramref name="deliveredSince"/>, oldest first.</summary>
    Task<List<DeliveredOrderInfo>> ListDeliveredAsync(DateTimeOffset deliveredSince, CancellationToken cancellationToken);

    /// <summary>
    /// Deliveries picked up by the driver at or after <paramref name="pickedUpSince"/> (on the way or already delivered),
    /// oldest first.
    /// </summary>
    Task<List<DeliveryProgressInfo>> ListPickedUpAsync(DateTimeOffset pickedUpSince, CancellationToken cancellationToken);

    /// <summary>
    /// Deliveries on trucks that left their hub at or after <paramref name="dispatchedSince"/> and haven't arrived in
    /// Dhaka yet (so no driver has picked them up), oldest truck first.
    /// </summary>
    Task<List<DeliveryOnTruckInfo>> ListOnDispatchedTrucksAsync(DateTimeOffset dispatchedSince, CancellationToken cancellationToken);

    /// <summary>One organization's deliveries handed over at or after <paramref name="deliveredSince"/>, newest first, with their products.</summary>
    Task<List<DeliveredOrderDetailsInfo>> ListDeliveredForOrganizationAsync(
        Guid organizationId, DateTimeOffset deliveredSince, CancellationToken cancellationToken);

    /// <summary>A cycle's delivered deliveries with their products (Money: the cycle report).</summary>
    Task<List<DeliveredOrderDetailsInfo>> ListDeliveredForCycleAsync(Guid cycleId, CancellationToken cancellationToken);

    /// <summary>
    /// Deliveries handed over at or after <paramref name="from"/> and before <paramref name="toExclusive"/>, with their
    /// hub and what the buyer accepted per product (Support: complaint rates).
    /// </summary>
    Task<List<DeliveredAtHubInfo>> ListDeliveredBetweenAsync(DateTimeOffset from, DateTimeOffset toExclusive, CancellationToken cancellationToken);

    /// <summary>Which week and hub these deliveries belong to (Support: complaint reports). Unknown ids are left out.</summary>
    Task<List<DeliveryPlaceInfo>> ListPlacesAsync(IReadOnlyCollection<Guid> deliveryIds, CancellationToken cancellationToken);

    /// <summary>The deliveries of these orders (orders without a delivery yet are left out).</summary>
    Task<List<OrderDeliveryInfo>> ListForOrdersAsync(IReadOnlyCollection<Guid> orderIds, CancellationToken cancellationToken);

    /// <summary>The delivery with its products if it has been delivered, otherwise null.</summary>
    Task<DeliveredOrderDetailsInfo?> GetDeliveredAsync(Guid deliveryId, CancellationToken cancellationToken);
}

/// <summary>A delivered order, as other business areas see it.</summary>
/// <param name="DeliveryId">Delivery id.</param>
/// <param name="OrderId">The order.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="DeliveredTotal">What the buyer pays for what they accepted (BDT).</param>
/// <param name="DeliveredAt">When it was handed over (UTC).</param>
public record DeliveredOrderInfo(Guid DeliveryId, Guid OrderId, Guid OrganizationId, decimal DeliveredTotal, DateTimeOffset DeliveredAt);

/// <summary>A delivery that has left the hub, as other business areas see it.</summary>
/// <param name="DeliveryId">Delivery id.</param>
/// <param name="OrganizationName">The buyer.</param>
/// <param name="ContactPhone">The buyer's phone number for deliveries.</param>
/// <param name="DriverUserId">The driver, or null.</param>
/// <param name="DeliveredAt">When it was handed over (UTC), or null while it is on the way.</param>
/// <param name="DeliveredTotal">What the buyer pays for what they accepted (BDT), or null while it is on the way.</param>
public record DeliveryProgressInfo(
    Guid DeliveryId,
    string OrganizationName,
    string ContactPhone,
    Guid? DriverUserId,
    DateTimeOffset? DeliveredAt,
    decimal? DeliveredTotal);

/// <summary>A delivered delivery with its hub and what the buyer accepted.</summary>
/// <param name="DeliveryId">Delivery id.</param>
/// <param name="HubId">The hub that packed it, or null if none was chosen.</param>
/// <param name="Lines">What the buyer accepted, per product.</param>
public record DeliveredAtHubInfo(Guid DeliveryId, Guid? HubId, List<AcceptedLineInfo> Lines);

/// <summary>Which week a delivery belongs to and which hub packed it.</summary>
/// <param name="DeliveryId">Delivery id.</param>
/// <param name="CycleId">The cycle (week).</param>
/// <param name="HubId">The hub that packed it, or null if none was chosen.</param>
public record DeliveryPlaceInfo(Guid DeliveryId, Guid CycleId, Guid? HubId);

/// <summary>A delivery on a truck on its way to Dhaka, as other business areas see it.</summary>
/// <param name="DeliveryId">Delivery id.</param>
/// <param name="ContactPhone">The buyer's phone number for deliveries.</param>
/// <param name="DeliverySlot">"Morning" or "Afternoon": when the buyer gets it.</param>
public record DeliveryOnTruckInfo(Guid DeliveryId, string ContactPhone, string DeliverySlot);

/// <summary>A delivered order with what the buyer accepted.</summary>
/// <param name="DeliveryId">Delivery id.</param>
/// <param name="OrderId">The order.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="DeliveredAt">When it was handed over (UTC).</param>
/// <param name="Lines">One per product.</param>
public record DeliveredOrderDetailsInfo(
    Guid DeliveryId,
    Guid OrderId,
    Guid OrganizationId,
    DateTimeOffset DeliveredAt,
    List<DeliveredLineInfo> Lines);

/// <summary>One delivered product.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="ProductNameBn">Name in Bangla.</param>
/// <param name="ProductNameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="AcceptedQuantity">What the buyer accepted at the door.</param>
/// <param name="UnitPrice">Price per unit (BDT).</param>
public record DeliveredLineInfo(
    Guid ProductId,
    string ProductNameBn,
    string ProductNameEn,
    string Unit,
    decimal AcceptedQuantity,
    decimal UnitPrice);

/// <summary>Where a delivery is, as other business areas see it.</summary>
public enum DeliveryProgress
{
    /// <summary>The hub is packing it.</summary>
    Packing,

    /// <summary>Packed, waiting for the driver.</summary>
    Packed,

    /// <summary>The driver picked it up and is on the way.</summary>
    OutForDelivery,

    /// <summary>Handed over to the buyer.</summary>
    Delivered,
}

/// <summary>An order's delivery and how far it has got.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="DeliveryId">The delivery.</param>
/// <param name="Progress">Packing, Packed, OutForDelivery or Delivered.</param>
/// <param name="PackedAt">When packing was done (UTC), or null.</param>
/// <param name="PickedUpAt">When the driver picked it up (UTC), or null.</param>
/// <param name="DeliveredAt">When it was handed over (UTC), or null.</param>
/// <param name="DeliveredTotal">What the buyer pays for what they accepted (BDT), or null before delivery.</param>
/// <param name="DriverUserId">The driver, or null.</param>
/// <param name="ReceiverName">Who received it, or null before delivery.</param>
/// <param name="AcceptedLines">What was accepted per product; empty before delivery.</param>
public record OrderDeliveryInfo(
    Guid OrderId,
    Guid DeliveryId,
    DeliveryProgress Progress,
    DateTimeOffset? PackedAt,
    DateTimeOffset? PickedUpAt,
    DateTimeOffset? DeliveredAt,
    decimal? DeliveredTotal,
    Guid? DriverUserId,
    string? ReceiverName,
    List<AcceptedLineInfo> AcceptedLines);

/// <summary>How much of one product the buyer accepted at the door.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="AcceptedQuantity">The accepted quantity.</param>
public record AcceptedLineInfo(Guid ProductId, decimal AcceptedQuantity);
