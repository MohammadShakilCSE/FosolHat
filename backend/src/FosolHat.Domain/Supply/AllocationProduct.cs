namespace FosolHat.Domain.Supply;

/// <summary>
/// A product as a farmer supplies it this week: its names, unit and this week's farmer price.
/// The service reads it from the cycle's published price list (Catalog) and passes it to <see cref="Allocation"/>.
/// </summary>
/// <param name="ProductId">Product id (Catalog).</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="FarmerPrice">What the farmer is paid per unit for grade B (BDT).</param>
/// <param name="GradeAPremiumPercent">Extra paid for grade A, e.g. 10 = +10 %.</param>
public record AllocationProduct(Guid ProductId, string NameBn, string NameEn, string Unit, decimal FarmerPrice, decimal GradeAPremiumPercent)
{
    /// <summary>True for products sold by the piece or dozen: quantities must be whole numbers.</summary>
    public bool WholeUnitsOnly => Unit != "Kg";
}
