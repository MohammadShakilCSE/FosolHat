namespace FosolHat.Domain.Fulfillment;

/// <summary>
/// One line of the order a <see cref="Delivery"/> is made from, as Ordering reported it when the delivery was created.
/// </summary>
/// <param name="ProductId">Product id.</param>
/// <param name="NameBn">Product name in Bangla.</param>
/// <param name="NameEn">Product name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Quantity">How many units were ordered.</param>
/// <param name="UnitPrice">The buyer price per unit (BDT).</param>
public record DeliveryOrderLine(Guid ProductId, string NameBn, string NameEn, string Unit, decimal Quantity, decimal UnitPrice);
