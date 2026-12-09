using FosolHat.Application.Common;
using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Ordering;

// The Ordering area answers other areas' questions about orders here, so they never need Ordering's code or tables.
public class OrderLookup : IOrderLookup
{
    private readonly OrderingDbContext _db;

    public OrderLookup(OrderingDbContext db)
    {
        _db = db;
    }

    public async Task<List<LockedOrderInfo>> ListLockedAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var orders = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .Where(o => o.CycleId == cycleId && o.Status == OrderStatus.Locked)
            .ToListAsync(cancellationToken);

        var result = new List<LockedOrderInfo>();
        foreach (var order in orders)
        {
            var lines = new List<OrderLineInfo>();
            foreach (var line in order.Lines)
            {
                lines.Add(new OrderLineInfo(line.ProductId, line.ProductNameBn, line.ProductNameEn, line.Unit, line.Quantity, line.UnitPrice));
            }

            result.Add(new LockedOrderInfo(order.Id, order.OrganizationId, lines));
        }

        return result;
    }
}
