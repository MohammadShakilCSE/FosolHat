using FosolHat.Domain.Common;

namespace FosolHat.Domain.Catalog;

/// <summary>
/// The price of one product in a <see cref="PriceList"/>. Created and changed only through its price list,
/// which checks the rules.
/// </summary>
public class PriceItem : Entity
{
    // Needed by EF Core to load items from the database.
    private PriceItem()
    {
    }

    // Internal: only PriceList creates and changes its items.
    internal PriceItem(Guid productId, decimal farmerPrice, decimal buyerPrice, decimal gradeAPremiumPercent)
    {
        ProductId = productId;
        FarmerPrice = farmerPrice;
        BuyerPrice = buyerPrice;
        GradeAPremiumPercent = gradeAPremiumPercent;
    }

    public Guid ProductId { get; private set; }

    /// <summary>What Fosol Hat pays the farmer per unit (BDT), for grade B.</summary>
    public decimal FarmerPrice { get; private set; }

    /// <summary>What the buyer pays per unit (BDT).</summary>
    public decimal BuyerPrice { get; private set; }

    /// <summary>Extra paid to the farmer for grade A produce, in percent of <see cref="FarmerPrice"/> (e.g. 10 = +10 %).</summary>
    public decimal GradeAPremiumPercent { get; private set; }

    internal void Change(decimal farmerPrice, decimal buyerPrice, decimal gradeAPremiumPercent)
    {
        FarmerPrice = farmerPrice;
        BuyerPrice = buyerPrice;
        GradeAPremiumPercent = gradeAPremiumPercent;
    }
}
