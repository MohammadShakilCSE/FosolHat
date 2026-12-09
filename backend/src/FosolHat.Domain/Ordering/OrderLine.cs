using FosolHat.Domain.Common;

namespace FosolHat.Domain.Ordering;

/// <summary>
/// One product in an <see cref="Order"/>: how much, and at what price. Created and changed only through its order.
/// The product's names, unit and price are copied in, so the order still reads the same if the catalogue changes later.
/// </summary>
public class OrderLine : Entity
{
    // Needed by EF Core to load lines from the database.
    private OrderLine()
    {
        ProductNameBn = "";
        ProductNameEn = "";
        Unit = "";
    }

    // Internal: only Order creates and changes its lines.
    internal OrderLine(OrderProduct product, decimal quantity)
    {
        ProductId = product.ProductId;
        ProductNameBn = product.NameBn;
        ProductNameEn = product.NameEn;
        Unit = product.Unit;
        UnitPrice = product.UnitPrice;
        Quantity = quantity;
    }

    public Guid ProductId { get; private set; }
    public string ProductNameBn { get; private set; }
    public string ProductNameEn { get; private set; }

    /// <summary>"Kg", "Piece" or "Dozen".</summary>
    public string Unit { get; private set; }

    /// <summary>How many units (up to 3 decimals for Kg, e.g. 2.5).</summary>
    public decimal Quantity { get; private set; }

    /// <summary>The buyer price per unit (BDT) from the cycle's published price list.</summary>
    public decimal UnitPrice { get; private set; }

    /// <summary>Quantity × unit price, rounded to the poisha (2 decimals).</summary>
    public decimal LineTotal => decimal.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero);

    internal void Change(OrderProduct product, decimal quantity)
    {
        ProductNameBn = product.NameBn;
        ProductNameEn = product.NameEn;
        Unit = product.Unit;
        UnitPrice = product.UnitPrice;
        Quantity = quantity;
    }
}
