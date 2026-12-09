using FosolHat.Domain.Catalog;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Catalog.Interfaces;

/// <summary>
/// Loads and adds price lists, always with their items. Does not save: call <see cref="ICatalogUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface IPriceListRepository
{
    /// <summary>Read-only list (changes are NOT saved), newest first. Only this cycle's lists when <paramref name="cycleId"/> is given.</summary>
    Task<List<PriceList>> ListAsync(Guid? cycleId, CancellationToken cancellationToken);

    /// <summary>The price list with its items, tracked so that changes are saved by the unit of work. Null if it does not exist.</summary>
    Task<PriceList?> GetByIdAsync(Guid priceListId, CancellationToken cancellationToken);

    /// <summary>The published price list of this cycle and market (read-only), or null if none is published yet.</summary>
    Task<PriceList?> GetPublishedAsync(Guid cycleId, Market market, CancellationToken cancellationToken);

    /// <summary>True if the cycle already has a price list (draft or published) for this market.</summary>
    Task<bool> ExistsAsync(Guid cycleId, Market market, CancellationToken cancellationToken);

    /// <summary>Marks a new price list (and its items) to be inserted on the next save.</summary>
    void Add(PriceList priceList);
}
