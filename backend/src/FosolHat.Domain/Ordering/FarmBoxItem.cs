using FosolHat.Domain.Common;

namespace FosolHat.Domain.Ordering;

/// <summary>One product in a week's farm box. Created only through <see cref="FarmBoxWeek.SetItems"/>.</summary>
public class FarmBoxItem : Entity
{
    // Needed by EF Core to load items from the database.
    private FarmBoxItem()
    {
        ProductNameBn = "";
        ProductNameEn = "";
        Unit = "";
    }

    internal FarmBoxItem(FarmBoxItemInput input)
    {
        ProductId = input.ProductId;
        ProductNameBn = input.NameBn;
        ProductNameEn = input.NameEn;
        Unit = input.Unit;
        Quantity = input.Quantity;
    }

    public Guid ProductId { get; private set; }

    /// <summary>Name in Bangla, copied from the price list.</summary>
    public string ProductNameBn { get; private set; }

    /// <summary>Name in English, copied from the price list.</summary>
    public string ProductNameEn { get; private set; }

    /// <summary>"Kg", "Piece" or "Dozen".</summary>
    public string Unit { get; private set; }

    /// <summary>How many units each box gets.</summary>
    public decimal Quantity { get; private set; }
}
