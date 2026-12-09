using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Catalog;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Catalog.Dtos;

/// <summary>A price list in the admin list (without its items).</summary>
/// <param name="Id">Price list id.</param>
/// <param name="CycleId">The cycle (week) these prices are for.</param>
/// <param name="Market">Dhaka or HubLocal.</param>
/// <param name="Status">Draft or Published.</param>
/// <param name="PublishedAt">When it was published (UTC), or null for a draft.</param>
/// <param name="UpdatedAt">When it last changed (UTC).</param>
/// <param name="ItemCount">Number of products on the list.</param>
public record PriceListSummaryDto(
    Guid Id,
    Guid CycleId,
    Market Market,
    PriceListStatus Status,
    DateTimeOffset? PublishedAt,
    DateTimeOffset UpdatedAt,
    int ItemCount)
{
    public static PriceListSummaryDto From(PriceList priceList)
    {
        return new PriceListSummaryDto(
            priceList.Id,
            priceList.CycleId,
            priceList.Market,
            priceList.Status,
            priceList.PublishedAt,
            priceList.UpdatedAt,
            priceList.Items.Count);
    }
}

/// <summary>A price list with all its prices.</summary>
/// <param name="Id">Price list id.</param>
/// <param name="CycleId">The cycle (week) these prices are for.</param>
/// <param name="Market">Dhaka or HubLocal.</param>
/// <param name="Status">Draft (can change) or Published (final, visible to buyers).</param>
/// <param name="PublishedAt">When it was published (UTC), or null for a draft.</param>
/// <param name="UpdatedAt">When it last changed (UTC).</param>
/// <param name="Items">One price per product, ordered by the product's English name.</param>
public record PriceListDto(
    Guid Id,
    Guid CycleId,
    Market Market,
    PriceListStatus Status,
    DateTimeOffset? PublishedAt,
    DateTimeOffset UpdatedAt,
    List<PriceItemDto> Items)
{
    /// <param name="priceList">The price list.</param>
    /// <param name="productsById">Products by id, for their names and units (the item only knows the product id).</param>
    public static PriceListDto From(PriceList priceList, IReadOnlyDictionary<Guid, Product> productsById)
    {
        var items = new List<PriceItemDto>();
        foreach (var item in priceList.Items)
        {
            // Products are never deleted, so every item's product exists.
            var product = productsById[item.ProductId];
            items.Add(PriceItemDto.From(item, product));
        }

        return new PriceListDto(
            priceList.Id,
            priceList.CycleId,
            priceList.Market,
            priceList.Status,
            priceList.PublishedAt,
            priceList.UpdatedAt,
            items.OrderBy(i => i.ProductNameEn).ToList());
    }
}

/// <summary>The price of one product in a price list.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="ProductNameBn">Product name in Bangla.</param>
/// <param name="ProductNameEn">Product name in English.</param>
/// <param name="Unit">The unit the prices are for: Kg, Piece or Dozen.</param>
/// <param name="FarmerPrice">What the farmer gets per unit for grade B (BDT).</param>
/// <param name="BuyerPrice">What the buyer pays per unit (BDT).</param>
/// <param name="GradeAPremiumPercent">Extra paid to the farmer for grade A, in percent of the farmer price.</param>
public record PriceItemDto(
    Guid ProductId,
    string ProductNameBn,
    string ProductNameEn,
    ProductUnit Unit,
    decimal FarmerPrice,
    decimal BuyerPrice,
    decimal GradeAPremiumPercent)
{
    public static PriceItemDto From(PriceItem item, Product product)
    {
        return new PriceItemDto(
            item.ProductId,
            product.NameBn,
            product.NameEn,
            product.Unit,
            item.FarmerPrice,
            item.BuyerPrice,
            item.GradeAPremiumPercent);
    }
}

/// <summary>Body for creating a draft price list.</summary>
/// <param name="CycleId">A cycle that is still accepting orders.</param>
/// <param name="Market">Dhaka or HubLocal. Only one price list per cycle and market.</param>
/// <param name="CopyFromPriceListId">
/// Optional: another price list (e.g. last week's) to copy the prices from. Products that are no longer active are left out.
/// </param>
public record CreatePriceListRequest(
    Guid CycleId,
    // Without this, a number like 7 would be accepted as a market even though no such market exists.
    [EnumDataType(typeof(Market))] Market Market,
    Guid? CopyFromPriceListId);

/// <summary>Body for setting one product's prices in a draft price list.</summary>
/// <param name="FarmerPrice">BDT per unit, more than 0, at most 2 decimals.</param>
/// <param name="BuyerPrice">BDT per unit, at least the farmer price, at most 2 decimals.</param>
/// <param name="GradeAPremiumPercent">0 to 100 (e.g. 10 = +10 % for grade A).</param>
public record SetPriceItemRequest(
    [Range(0.01, 9_999_999_999.99)] decimal FarmerPrice,
    [Range(0.01, 9_999_999_999.99)] decimal BuyerPrice,
    [Range(0, 100)] decimal GradeAPremiumPercent);
