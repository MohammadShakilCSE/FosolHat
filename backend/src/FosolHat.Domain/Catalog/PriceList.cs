using FosolHat.Domain.Common;

namespace FosolHat.Domain.Catalog;

/// <summary>
/// The prices of one cycle (week) in one market: for each product, what the farmer gets and what the buyer pays.
/// Ops prepare it as a Draft and then publish it. Once published it never changes, because orders lock at these prices.
/// There is at most one price list per cycle and market.
/// </summary>
public class PriceList : Entity
{
    /// <summary>Largest price the database can hold (numeric(12,2)).</summary>
    public const decimal MaxPrice = 9_999_999_999.99m;

    private readonly List<PriceItem> _items = new();

    // Needed by EF Core to load price lists from the database.
    private PriceList()
    {
    }

    public PriceList(Guid cycleId, Market market, DateTimeOffset now)
    {
        CycleId = cycleId;
        Market = market;
        Status = PriceListStatus.Draft;
        UpdatedAt = now;
    }

    /// <summary>The cycle (week) these prices are for. The cycle itself belongs to the Cycles area.</summary>
    public Guid CycleId { get; private set; }

    public Market Market { get; private set; }
    public PriceListStatus Status { get; private set; }

    /// <summary>When it was published (UTC), or null while it is a draft.</summary>
    public DateTimeOffset? PublishedAt { get; private set; }

    /// <summary>When the list or one of its items last changed (UTC).</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<PriceItem> Items => _items;

    /// <summary>Adds the product to the list, or changes its prices if it is already there. Drafts only.</summary>
    public void SetItem(Guid productId, decimal farmerPrice, decimal buyerPrice, decimal gradeAPremiumPercent, DateTimeOffset now)
    {
        EnsureDraft();

        if (!IsValidPrice(farmerPrice) || !IsValidPrice(buyerPrice))
        {
            throw new BusinessRuleException(
                "price_item.invalid_price", "Prices must be more than 0 and have at most 2 decimal places.");
        }

        if (buyerPrice < farmerPrice)
        {
            throw new BusinessRuleException(
                "price_item.buyer_below_farmer", "The buyer price cannot be lower than the farmer price.");
        }

        if (gradeAPremiumPercent < 0 || gradeAPremiumPercent > 100 || decimal.Round(gradeAPremiumPercent, 2) != gradeAPremiumPercent)
        {
            throw new BusinessRuleException(
                "price_item.invalid_premium", "The grade A premium must be between 0 and 100 percent, with at most 2 decimal places.");
        }

        var existingItem = _items.Find(item => item.ProductId == productId);
        if (existingItem == null)
        {
            _items.Add(new PriceItem(productId, farmerPrice, buyerPrice, gradeAPremiumPercent));
        }
        else
        {
            existingItem.Change(farmerPrice, buyerPrice, gradeAPremiumPercent);
        }

        UpdatedAt = now;
    }

    /// <summary>Takes the product off the list. Does nothing if it isn't on it. Drafts only.</summary>
    public void RemoveItem(Guid productId, DateTimeOffset now)
    {
        EnsureDraft();

        var existingItem = _items.Find(item => item.ProductId == productId);
        if (existingItem != null)
        {
            _items.Remove(existingItem);
        }

        UpdatedAt = now;
    }

    /// <summary>Makes the prices visible to buyers. After this, the list can't change.</summary>
    public void Publish(DateTimeOffset now)
    {
        EnsureDraft();

        if (_items.Count == 0)
        {
            throw new BusinessRuleException("price_list.empty", "A price list needs at least one product before it can be published.");
        }

        Status = PriceListStatus.Published;
        PublishedAt = now;
        UpdatedAt = now;
    }

    private void EnsureDraft()
    {
        if (Status != PriceListStatus.Draft)
        {
            throw new BusinessRuleException(
                "price_list.already_published", "This price list is published; its prices can no longer change.");
        }
    }

    private static bool IsValidPrice(decimal price)
    {
        return price > 0 && price <= MaxPrice && decimal.Round(price, 2) == price;
    }
}
