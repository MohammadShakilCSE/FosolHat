using FosolHat.Domain.Common;

namespace FosolHat.Domain.Ordering;

/// <summary>
/// One product in a <see cref="StandingOrder"/>: how much of it the organization wants every week.
/// There is no price: each week's order uses that week's price. Created only through its standing order.
/// </summary>
public class StandingOrderLine : Entity
{
    // Needed by EF Core to load lines from the database.
    private StandingOrderLine()
    {
        ProductNameBn = "";
        ProductNameEn = "";
        Unit = "";
    }

    // Internal: only StandingOrder creates its lines, copied from an order line.
    internal StandingOrderLine(OrderLine orderLine)
    {
        ProductId = orderLine.ProductId;
        ProductNameBn = orderLine.ProductNameBn;
        ProductNameEn = orderLine.ProductNameEn;
        Unit = orderLine.Unit;
        Quantity = orderLine.Quantity;
    }

    public Guid ProductId { get; private set; }

    /// <summary>Name in Bangla when it was saved, to show the template. Each week's order uses that week's names.</summary>
    public string ProductNameBn { get; private set; }

    /// <summary>Name in English when it was saved.</summary>
    public string ProductNameEn { get; private set; }

    /// <summary>"Kg", "Piece" or "Dozen" when it was saved. If the product's unit changes, the line is skipped.</summary>
    public string Unit { get; private set; }

    /// <summary>How many units every week.</summary>
    public decimal Quantity { get; private set; }
}
