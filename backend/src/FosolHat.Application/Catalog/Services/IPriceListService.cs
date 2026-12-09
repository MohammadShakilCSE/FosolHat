using FosolHat.Application.Catalog.Dtos;

namespace FosolHat.Application.Catalog.Services;

/// <summary>
/// Weekly price lists: ops prepare one draft per cycle and market, set each product's prices, then publish it.
/// Changes are only allowed while the cycle is accepting orders, and never after publishing.
/// </summary>
public interface IPriceListService
{
    /// <summary>Price lists, newest first; only this cycle's when <paramref name="cycleId"/> is given.</summary>
    Task<List<PriceListSummaryDto>> GetAllAsync(Guid? cycleId, CancellationToken cancellationToken);

    /// <summary>One price list with its prices. Throws <c>price_list.not_found</c>.</summary>
    Task<PriceListDto> GetAsync(Guid priceListId, CancellationToken cancellationToken);

    /// <summary>
    /// Creates a draft, optionally copying the prices of another list (inactive products are skipped).
    /// Throws <c>cycle.not_found</c>, <c>price_list.not_found</c> (copy source), <c>price_list.cycle_closed</c>, <c>price_list.already_exists</c>.
    /// </summary>
    Task<PriceListDto> CreateAsync(CreatePriceListRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a product to a draft or changes its prices. Throws <c>price_list.not_found</c>, <c>product.not_found</c>,
    /// <c>price_list.product_inactive</c>, <c>price_list.cycle_closed</c>, <c>price_list.already_published</c> and the <c>price_item.*</c> rules.
    /// </summary>
    Task<PriceListDto> SetItemAsync(Guid priceListId, Guid productId, SetPriceItemRequest request, CancellationToken cancellationToken);

    /// <summary>Takes a product off a draft (safe if it isn't on it). Throws <c>price_list.not_found</c>, <c>price_list.cycle_closed</c>, <c>price_list.already_published</c>.</summary>
    Task<PriceListDto> RemoveItemAsync(Guid priceListId, Guid productId, CancellationToken cancellationToken);

    /// <summary>Publishes a draft: buyers see the prices, and they can't change any more. Throws <c>price_list.not_found</c>, <c>price_list.cycle_closed</c>, <c>price_list.already_published</c>, <c>price_list.empty</c>.</summary>
    Task<PriceListDto> PublishAsync(Guid priceListId, CancellationToken cancellationToken);
}
