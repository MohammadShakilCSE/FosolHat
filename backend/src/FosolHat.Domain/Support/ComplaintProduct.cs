namespace FosolHat.Domain.Support;

/// <summary>
/// The delivered product a complaint is about, as Fulfillment recorded it. Passed into <see cref="Complaint"/>.
/// </summary>
/// <param name="DeliveryId">The delivery.</param>
/// <param name="OrderId">The order.</param>
/// <param name="OrganizationId">The buyer organization the delivery belongs to.</param>
/// <param name="DeliveredAt">When it was handed over (UTC).</param>
/// <param name="ProductId">The product.</param>
/// <param name="ProductNameBn">Name in Bangla.</param>
/// <param name="ProductNameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="AcceptedQuantity">What the buyer accepted at the door (and pays for).</param>
/// <param name="UnitPrice">Price per unit (BDT).</param>
public record ComplaintProduct(
    Guid DeliveryId,
    Guid OrderId,
    Guid OrganizationId,
    DateTimeOffset DeliveredAt,
    Guid ProductId,
    string ProductNameBn,
    string ProductNameEn,
    string Unit,
    decimal AcceptedQuantity,
    decimal UnitPrice);
