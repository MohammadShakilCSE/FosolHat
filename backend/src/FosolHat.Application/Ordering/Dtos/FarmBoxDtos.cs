using System.ComponentModel.DataAnnotations;
using FosolHat.Application.Common;
using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Dtos;

/// <summary>A farm box, as ops see it.</summary>
/// <param name="Id">Box id.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="DescriptionEn">Who it is for, in English, or null.</param>
/// <param name="DescriptionBn">Who it is for, in Bangla, or null.</param>
/// <param name="ApproxPrice">What a box usually costs a week (BDT).</param>
/// <param name="IsActive">False when it is no longer offered.</param>
/// <param name="ActiveSubscribers">Subscriptions that are not paused.</param>
/// <param name="CreatedAt">When it was created (UTC).</param>
/// <param name="UpdatedAt">When it last changed (UTC).</param>
public record FarmBoxDto(
    Guid Id,
    string NameEn,
    string NameBn,
    string? DescriptionEn,
    string? DescriptionBn,
    decimal ApproxPrice,
    bool IsActive,
    int ActiveSubscribers,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static FarmBoxDto From(FarmBox box, int activeSubscribers)
    {
        return new FarmBoxDto(
            box.Id, box.NameEn, box.NameBn, box.DescriptionEn, box.DescriptionBn, box.ApproxPrice, box.IsActive, activeSubscribers,
            box.CreatedAt, box.UpdatedAt);
    }
}

/// <summary>Body for creating or changing a farm box.</summary>
/// <param name="NameEn">Name in English, 2 to 100 characters.</param>
/// <param name="NameBn">Name in Bangla, 2 to 100 characters.</param>
/// <param name="DescriptionEn">Who it is for, in English (optional, at most 300 characters).</param>
/// <param name="DescriptionBn">Who it is for, in Bangla (optional, at most 300 characters).</param>
/// <param name="ApproxPrice">What a box usually costs a week (BDT), more than 0, at most 100 000, 2 decimals.</param>
public record SaveFarmBoxRequest(
    [Required, StringLength(100, MinimumLength = 2)] string NameEn,
    [Required, StringLength(100, MinimumLength = 2)] string NameBn,
    [StringLength(300)] string? DescriptionEn,
    [StringLength(300)] string? DescriptionBn,
    [Range(0.01, 100_000)] decimal ApproxPrice);

/// <summary>A box's contents in one cycle (week).</summary>
/// <param name="FarmBoxId">The box.</param>
/// <param name="CycleId">The cycle (week).</param>
/// <param name="IsSent">True once ops sent it to subscribers: it can't change any more.</param>
/// <param name="SentAt">When it was sent (UTC), or null.</param>
/// <param name="Items">The products, by English name, with their price this week.</param>
/// <param name="EstimatedTotal">What the box costs at this week's Dhaka prices (BDT). Each subscriber pays their own market's prices.</param>
public record FarmBoxWeekDto(Guid FarmBoxId, Guid CycleId, bool IsSent, DateTimeOffset? SentAt, List<FarmBoxItemDto> Items, decimal EstimatedTotal)
{
    /// <summary>The week, priced with this cycle's Dhaka prices. <paramref name="week"/> null = not started (empty).</summary>
    public static FarmBoxWeekDto From(Guid farmBoxId, Guid cycleId, FarmBoxWeek? week, List<ProductPriceInfo> dhakaPrices)
    {
        var items = new List<FarmBoxItemDto>();
        if (week != null)
        {
            foreach (var item in week.Items.OrderBy(i => i.ProductNameEn))
            {
                var price = dhakaPrices.Find(p => p.ProductId == item.ProductId);
                decimal? lineTotal = price == null ? null : decimal.Round(price.BuyerPrice * item.Quantity, 2);
                items.Add(new FarmBoxItemDto(
                    item.ProductId, item.ProductNameBn, item.ProductNameEn, item.Unit, item.Quantity, price?.BuyerPrice, lineTotal));
            }
        }

        var total = items.Sum(i => i.LineTotal ?? 0);
        return new FarmBoxWeekDto(farmBoxId, cycleId, week?.SentAt != null, week?.SentAt, items, total);
    }
}

/// <summary>One product in a week's box.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="ProductNameBn">Name in Bangla.</param>
/// <param name="ProductNameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Quantity">Units in each box.</param>
/// <param name="UnitPrice">This week's Dhaka price per unit (BDT), or null if it isn't on the price list.</param>
/// <param name="LineTotal">Quantity × unit price (BDT), or null.</param>
public record FarmBoxItemDto(
    Guid ProductId, string ProductNameBn, string ProductNameEn, string Unit, decimal Quantity, decimal? UnitPrice, decimal? LineTotal);

/// <summary>Body for setting a box's contents in one cycle (replaces what was there).</summary>
/// <param name="Items">The products and quantities; empty clears the box.</param>
public record SaveFarmBoxWeekRequest([Required] List<FarmBoxItemRequest> Items);

/// <summary>One product for a week's box.</summary>
/// <param name="ProductId">A product on the cycle's published price list.</param>
/// <param name="Quantity">Units in each box: more than 0, at most 10 000; whole numbers for pieces and dozens.</param>
public record FarmBoxItemRequest(Guid ProductId, [Range(0.001, 10_000)] decimal Quantity);

/// <summary>A farm box as buyers see it, with this week's contents once ops have sent them.</summary>
/// <param name="Id">Box id.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="DescriptionEn">Who it is for, in English, or null.</param>
/// <param name="DescriptionBn">Who it is for, in Bangla, or null.</param>
/// <param name="ApproxPrice">What a box usually costs a week (BDT).</param>
/// <param name="ThisWeek">This week's contents with Dhaka prices, or null when they aren't decided yet.</param>
public record PublicFarmBoxDto(
    Guid Id, string NameEn, string NameBn, string? DescriptionEn, string? DescriptionBn, decimal ApproxPrice, FarmBoxWeekDto? ThisWeek);

/// <summary>The caller's organization's farm box subscription.</summary>
/// <param name="FarmBoxId">The box.</param>
/// <param name="FarmBoxNameEn">The box's name in English.</param>
/// <param name="FarmBoxNameBn">The box's name in Bangla.</param>
/// <param name="ApproxPrice">What the box usually costs a week (BDT).</param>
/// <param name="IsPaused">True while paused: no orders are created.</param>
/// <param name="UpdatedAt">When it last changed (UTC).</param>
public record FarmBoxSubscriptionDto(
    Guid FarmBoxId, string FarmBoxNameEn, string FarmBoxNameBn, decimal ApproxPrice, bool IsPaused, DateTimeOffset UpdatedAt)
{
    public static FarmBoxSubscriptionDto From(FarmBoxSubscription subscription, FarmBox box)
    {
        return new FarmBoxSubscriptionDto(box.Id, box.NameEn, box.NameBn, box.ApproxPrice, subscription.IsPaused, subscription.UpdatedAt);
    }
}

/// <summary>Body for subscribing to a box, or switching to another one.</summary>
/// <param name="FarmBoxId">An offered box.</param>
public record SubscribeFarmBoxRequest(Guid FarmBoxId);
