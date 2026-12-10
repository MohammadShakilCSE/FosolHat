using FosolHat.Domain.Common;

namespace FosolHat.Application.Common;

/// <summary>
/// Read-only facts about products and their weekly prices, for business areas other than Catalog (Ordering, Supply).
/// Implemented by the Catalog area in Infrastructure, so other areas never use Catalog's code or tables directly.
/// </summary>
public interface ICatalogLookup
{
    /// <summary>
    /// The active products on the cycle's published price list for this market, with their buyer and farmer prices.
    /// Empty when no price list is published for the cycle and market yet.
    /// </summary>
    Task<List<ProductPriceInfo>> GetPricesAsync(Guid cycleId, Market market, CancellationToken cancellationToken);

    /// <summary>An active product, or null when it doesn't exist or is inactive (Supply: farmer crops).</summary>
    Task<ProductInfo?> GetActiveProductAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>All active products, ordered by English name (Supply: choosing a farmer's crops).</summary>
    Task<List<ProductInfo>> ListActiveProductsAsync(CancellationToken cancellationToken);
}

/// <summary>A product without prices, as other business areas see it.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="Unit">How it is sold: "Kg", "Piece" or "Dozen".</param>
public record ProductInfo(Guid ProductId, string NameBn, string NameEn, string Unit);

/// <summary>A product with its price for one cycle, as other business areas see it.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="Unit">How it is sold: "Kg", "Piece" or "Dozen".</param>
/// <param name="BuyerPrice">What the buyer pays per unit this cycle (BDT).</param>
/// <param name="FarmerPrice">What the farmer is paid per unit this cycle for grade B (BDT).</param>
/// <param name="GradeAPremiumPercent">Extra paid to the farmer for grade A, e.g. 10 = +10 %.</param>
public record ProductPriceInfo(
    Guid ProductId, string NameBn, string NameEn, string Unit, decimal BuyerPrice, decimal FarmerPrice, decimal GradeAPremiumPercent)
{
    /// <summary>True when only whole numbers can be ordered (pieces and dozens, not kilograms).</summary>
    public bool WholeUnitsOnly => Unit != "Kg";
}
