using FosolHat.Domain.Common;

namespace FosolHat.Domain.Supply;

/// <summary>
/// A product a farmer grows, and how much they can usually bring in a week. Ops use it to choose farmers when planning
/// allocations. Created and changed only through <see cref="Farmer.SetCrop"/>.
/// </summary>
public class FarmerCrop : Entity
{
    // Needed by EF Core to load crops from the database.
    private FarmerCrop()
    {
        ProductNameBn = "";
        ProductNameEn = "";
        Unit = "";
    }

    internal FarmerCrop(CropProduct product, decimal? weeklyQuantity, DateTimeOffset now)
    {
        ProductId = product.ProductId;
        ProductNameBn = product.NameBn;
        ProductNameEn = product.NameEn;
        Unit = product.Unit;
        WeeklyQuantity = weeklyQuantity;
        AddedAt = now;
        UpdatedAt = now;
    }

    /// <summary>The product (Catalog). Its names and unit are copied in, like on an allocation.</summary>
    public Guid ProductId { get; private set; }

    public string ProductNameBn { get; private set; }
    public string ProductNameEn { get; private set; }

    /// <summary>"Kg", "Piece" or "Dozen".</summary>
    public string Unit { get; private set; }

    /// <summary>How many units the farmer can usually bring in a week, or null when not known.</summary>
    public decimal? WeeklyQuantity { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    internal void ChangeWeeklyQuantity(decimal? weeklyQuantity, DateTimeOffset now)
    {
        WeeklyQuantity = weeklyQuantity;
        UpdatedAt = now;
    }
}
