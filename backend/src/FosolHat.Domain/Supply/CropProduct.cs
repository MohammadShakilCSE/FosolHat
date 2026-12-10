namespace FosolHat.Domain.Supply;

/// <summary>
/// A product as a farmer grows it: its names and unit. The service reads it from Catalog and passes it to
/// <see cref="Farmer.SetCrop"/>.
/// </summary>
/// <param name="ProductId">Product id (Catalog).</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
public record CropProduct(Guid ProductId, string NameBn, string NameEn, string Unit)
{
    /// <summary>True for products sold by the piece or dozen: quantities must be whole numbers.</summary>
    public bool WholeUnitsOnly => Unit != "Kg";
}
