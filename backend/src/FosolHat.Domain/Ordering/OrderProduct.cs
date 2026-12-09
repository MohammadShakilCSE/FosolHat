namespace FosolHat.Domain.Ordering;

/// <summary>
/// A product as the buyer orders it this week: its names, unit and this week's buyer price.
/// The service reads it from the cycle's published price list (Catalog) and passes it to <see cref="Order.SetLine"/>.
/// </summary>
/// <param name="ProductId">Product id (Catalog).</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="Unit">How it is sold: "Kg", "Piece" or "Dozen".</param>
/// <param name="UnitPrice">This week's buyer price per unit (BDT).</param>
/// <param name="WholeUnitsOnly">True for products sold by the piece or dozen: 1.5 pieces can't be ordered.</param>
public record OrderProduct(Guid ProductId, string NameBn, string NameEn, string Unit, decimal UnitPrice, bool WholeUnitsOnly);
