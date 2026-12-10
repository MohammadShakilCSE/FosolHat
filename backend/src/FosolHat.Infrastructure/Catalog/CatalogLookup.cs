using FosolHat.Application.Common;
using FosolHat.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using FosolHat.Domain.Common;

namespace FosolHat.Infrastructure.Catalog;

// The Catalog area answers other areas' questions about products and prices here, so they never need Catalog's code or tables.
public class CatalogLookup : ICatalogLookup
{
    private readonly CatalogDbContext _db;

    public CatalogLookup(CatalogDbContext db)
    {
        _db = db;
    }

    public async Task<List<ProductPriceInfo>> GetPricesAsync(Guid cycleId, Market market, CancellationToken cancellationToken)
    {
        var query =
            from priceList in _db.PriceLists.AsNoTracking()
            from item in priceList.Items
            join product in _db.Products.AsNoTracking() on item.ProductId equals product.Id
            where priceList.CycleId == cycleId
                && priceList.Market == market
                && priceList.Status == PriceListStatus.Published
                && product.IsActive
            select new { product.Id, product.NameBn, product.NameEn, product.Unit, item.BuyerPrice, item.FarmerPrice, item.GradeAPremiumPercent };

        var rows = await query.ToListAsync(cancellationToken);

        // The unit becomes text here, because other areas can't use Catalog's ProductUnit enum.
        var result = new List<ProductPriceInfo>();
        foreach (var row in rows)
        {
            result.Add(new ProductPriceInfo(
                row.Id, row.NameBn, row.NameEn, row.Unit.ToString(), row.BuyerPrice, row.FarmerPrice, row.GradeAPremiumPercent));
        }

        return result;
    }

    public async Task<ProductInfo?> GetActiveProductAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId && p.IsActive, cancellationToken);
        if (product == null)
        {
            return null;
        }

        return new ProductInfo(product.Id, product.NameBn, product.NameEn, product.Unit.ToString());
    }

    public async Task<List<ProductInfo>> ListActiveProductsAsync(CancellationToken cancellationToken)
    {
        var products = await _db.Products.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.NameEn).ToListAsync(cancellationToken);

        var result = new List<ProductInfo>();
        foreach (var product in products)
        {
            result.Add(new ProductInfo(product.Id, product.NameBn, product.NameEn, product.Unit.ToString()));
        }

        return result;
    }
}
