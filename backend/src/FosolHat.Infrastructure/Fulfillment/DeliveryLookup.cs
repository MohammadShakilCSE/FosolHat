using FosolHat.Application.Common;
using FosolHat.Domain.Fulfillment;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Fulfillment;

// The Fulfillment area answers other areas' questions about deliveries here, so they never need Fulfillment's code or tables.
public class DeliveryLookup : IDeliveryLookup
{
    private readonly FulfillmentDbContext _db;

    public DeliveryLookup(FulfillmentDbContext db)
    {
        _db = db;
    }

    public async Task<List<DeliveredOrderInfo>> ListDeliveredAsync(DateTimeOffset deliveredSince, CancellationToken cancellationToken)
    {
        // The lines are loaded because the delivered total is computed in C# (Delivery.DeliveredTotal).
        var deliveries = await _db.Deliveries
            .AsNoTracking()
            .Include(d => d.Lines)
            .Where(d => d.Status == DeliveryStatus.Delivered && d.DeliveredAt >= deliveredSince)
            .OrderBy(d => d.DeliveredAt)
            .ToListAsync(cancellationToken);

        var result = new List<DeliveredOrderInfo>();
        foreach (var delivery in deliveries)
        {
            result.Add(new DeliveredOrderInfo(
                delivery.Id, delivery.OrderId, delivery.OrganizationId, delivery.DeliveredTotal ?? 0, delivery.DeliveredAt!.Value));
        }

        return result;
    }

    public async Task<List<DeliveryProgressInfo>> ListPickedUpAsync(DateTimeOffset pickedUpSince, CancellationToken cancellationToken)
    {
        // The lines are loaded because the delivered total is computed in C# (Delivery.DeliveredTotal).
        var deliveries = await _db.Deliveries
            .AsNoTracking()
            .Include(d => d.Lines)
            .Where(d => d.PickedUpAt >= pickedUpSince)
            .OrderBy(d => d.PickedUpAt)
            .ToListAsync(cancellationToken);

        var result = new List<DeliveryProgressInfo>();
        foreach (var delivery in deliveries)
        {
            result.Add(new DeliveryProgressInfo(
                delivery.Id,
                delivery.OrganizationName,
                delivery.ContactPhone,
                delivery.DriverUserId,
                delivery.DeliveredAt,
                delivery.DeliveredTotal));
        }

        return result;
    }

    public async Task<List<DeliveredOrderDetailsInfo>> ListDeliveredForOrganizationAsync(
        Guid organizationId, DateTimeOffset deliveredSince, CancellationToken cancellationToken)
    {
        var deliveries = await _db.Deliveries
            .AsNoTracking()
            .Include(d => d.Lines)
            .Where(d => d.OrganizationId == organizationId
                && d.Status == DeliveryStatus.Delivered
                && d.DeliveredAt >= deliveredSince)
            .OrderByDescending(d => d.DeliveredAt)
            .ToListAsync(cancellationToken);

        return deliveries.Select(ToDetails).ToList();
    }

    public async Task<DeliveredOrderDetailsInfo?> GetDeliveredAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await _db.Deliveries
            .AsNoTracking()
            .Include(d => d.Lines)
            .FirstOrDefaultAsync(d => d.Id == deliveryId && d.Status == DeliveryStatus.Delivered, cancellationToken);

        if (delivery == null)
        {
            return null;
        }

        return ToDetails(delivery);
    }

    private static DeliveredOrderDetailsInfo ToDetails(Delivery delivery)
    {
        var lines = new List<DeliveredLineInfo>();
        foreach (var line in delivery.Lines)
        {
            lines.Add(new DeliveredLineInfo(
                line.ProductId, line.ProductNameBn, line.ProductNameEn, line.Unit, line.AcceptedQuantity ?? 0, line.UnitPrice));
        }

        return new DeliveredOrderDetailsInfo(delivery.Id, delivery.OrderId, delivery.OrganizationId, delivery.DeliveredAt!.Value, lines);
    }
}
