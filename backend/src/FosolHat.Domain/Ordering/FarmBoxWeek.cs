using FosolHat.Domain.Common;

namespace FosolHat.Domain.Ordering;

/// <summary>
/// What is in a <see cref="FarmBox"/> in one cycle (week). Ops fill it in, then <see cref="Send"/> it: from then on the
/// farm-box job gives every subscriber a draft order with these contents, and the contents can't change any more
/// (subscribers who already got their order would not see the change). At most one per box and cycle.
/// </summary>
public class FarmBoxWeek : Entity
{
    /// <summary>Most products in one week's box.</summary>
    public const int MaxItems = 30;

    private readonly List<FarmBoxItem> _items = new();

    // Needed by EF Core to load weeks from the database.
    private FarmBoxWeek()
    {
    }

    /// <param name="farmBoxId">The box.</param>
    /// <param name="cycleId">The cycle (week).</param>
    /// <param name="now">The current time (UTC).</param>
    public FarmBoxWeek(Guid farmBoxId, Guid cycleId, DateTimeOffset now)
    {
        FarmBoxId = farmBoxId;
        CycleId = cycleId;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid FarmBoxId { get; private set; }

    /// <summary>The cycle (week). It belongs to the Cycles area.</summary>
    public Guid CycleId { get; private set; }

    /// <summary>When ops sent it to subscribers (UTC), or null while it is still being filled in.</summary>
    public DateTimeOffset? SentAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<FarmBoxItem> Items => _items;

    /// <summary>
    /// Replaces the contents. Throws <c>farm_box_week.already_sent</c>, <c>farm_box_week.too_many_items</c>,
    /// <c>farm_box_week.duplicate_product</c>, <c>farm_box_item.invalid_quantity</c>, <c>farm_box_item.whole_units_only</c>.
    /// </summary>
    /// <param name="items">The products (from the cycle's price list) and quantities. Empty clears the box.</param>
    /// <param name="now">The current time (UTC).</param>
    public void SetItems(IReadOnlyList<FarmBoxItemInput> items, DateTimeOffset now)
    {
        if (SentAt != null)
        {
            throw new BusinessRuleException("farm_box_week.already_sent", "This week's box was already sent to subscribers.");
        }

        if (items.Count > MaxItems)
        {
            throw new BusinessRuleException("farm_box_week.too_many_items", $"A box can hold at most {MaxItems} products.");
        }

        if (items.Select(item => item.ProductId).Distinct().Count() != items.Count)
        {
            throw new BusinessRuleException("farm_box_week.duplicate_product", "Each product can be in the box only once.");
        }

        foreach (var item in items)
        {
            if (item.Quantity <= 0 || item.Quantity > Order.MaxQuantity || decimal.Round(item.Quantity, 3) != item.Quantity)
            {
                throw new BusinessRuleException(
                    "farm_box_item.invalid_quantity",
                    $"The quantity must be more than 0 and at most {Order.MaxQuantity}, with at most 3 decimal places.");
            }

            if (item.Unit != "Kg" && decimal.Truncate(item.Quantity) != item.Quantity)
            {
                throw new BusinessRuleException(
                    "farm_box_item.whole_units_only", "This product is sold by the piece or dozen: use a whole number.");
            }
        }

        _items.Clear();
        foreach (var item in items)
        {
            _items.Add(new FarmBoxItem(item));
        }

        UpdatedAt = now;
    }

    /// <summary>
    /// Sends the contents to subscribers: their orders are created within a minute. Can't be undone.
    /// Throws <c>farm_box_week.already_sent</c>, <c>farm_box_week.empty</c>.
    /// </summary>
    public void Send(DateTimeOffset now)
    {
        if (SentAt != null)
        {
            throw new BusinessRuleException("farm_box_week.already_sent", "This week's box was already sent to subscribers.");
        }

        if (_items.Count == 0)
        {
            throw new BusinessRuleException("farm_box_week.empty", "Add products to the box before sending it.");
        }

        SentAt = now;
        UpdatedAt = now;
    }
}

/// <summary>A product and quantity for <see cref="FarmBoxWeek.SetItems"/>; the names and unit come from the price list.</summary>
/// <param name="ProductId">Product id (Catalog).</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Quantity">How many units each box gets.</param>
public record FarmBoxItemInput(Guid ProductId, string NameBn, string NameEn, string Unit, decimal Quantity);
