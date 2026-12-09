using FosolHat.Domain.Common;

namespace FosolHat.Domain.Fulfillment;

/// <summary>
/// One product in a <see cref="Delivery"/>: what was ordered, and what the buyer accepted at the door.
/// Created and changed only through its delivery.
/// </summary>
public class DeliveryLine : Entity
{
    // Needed by EF Core to load lines from the database.
    private DeliveryLine()
    {
        ProductNameBn = "";
        ProductNameEn = "";
        Unit = "";
    }

    // Internal: only Delivery creates its lines.
    internal DeliveryLine(DeliveryOrderLine line)
    {
        ProductId = line.ProductId;
        ProductNameBn = line.NameBn;
        ProductNameEn = line.NameEn;
        Unit = line.Unit;
        OrderedQuantity = line.Quantity;
        UnitPrice = line.UnitPrice;
    }

    public Guid ProductId { get; private set; }
    public string ProductNameBn { get; private set; }
    public string ProductNameEn { get; private set; }

    /// <summary>"Kg", "Piece" or "Dozen".</summary>
    public string Unit { get; private set; }

    /// <summary>How many units the buyer ordered.</summary>
    public decimal OrderedQuantity { get; private set; }

    /// <summary>The buyer price per unit (BDT), from the order.</summary>
    public decimal UnitPrice { get; private set; }

    /// <summary>How many units the buyer accepted at delivery (0 up to the ordered quantity), or null before delivery.</summary>
    public decimal? AcceptedQuantity { get; private set; }

    /// <summary>True for products counted by the piece or dozen.</summary>
    public bool WholeUnitsOnly => Unit != "Kg";

    /// <summary>Ordered quantity × unit price, rounded to the poisha (2 decimals).</summary>
    public decimal OrderedTotal => decimal.Round(OrderedQuantity * UnitPrice, 2, MidpointRounding.AwayFromZero);

    /// <summary>Accepted quantity × unit price, rounded to the poisha; null before delivery.</summary>
    public decimal? AcceptedTotal =>
        AcceptedQuantity == null ? null : decimal.Round(AcceptedQuantity.Value * UnitPrice, 2, MidpointRounding.AwayFromZero);

    internal void Accept(decimal quantity)
    {
        if (quantity < 0 || quantity > OrderedQuantity || decimal.Round(quantity, 3) != quantity)
        {
            throw new BusinessRuleException(
                "delivery_line.invalid_quantity",
                $"The accepted quantity of {ProductNameEn} must be between 0 and the ordered {OrderedQuantity:0.###}, with at most 3 decimal places.");
        }

        if (WholeUnitsOnly && decimal.Truncate(quantity) != quantity)
        {
            throw new BusinessRuleException(
                "delivery_line.whole_units_only", $"{ProductNameEn} is counted by the piece or dozen: use a whole number.");
        }

        AcceptedQuantity = quantity;
    }
}
