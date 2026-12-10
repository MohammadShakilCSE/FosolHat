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

    public async Task<List<DeliveryOnTruckInfo>> ListOnDispatchedTrucksAsync(
        DateTimeOffset dispatchedSince, CancellationToken cancellationToken)
    {
        var rows = await (
            from delivery in _db.Deliveries.AsNoTracking()
            join shipment in _db.Shipments.AsNoTracking() on delivery.ShipmentId equals shipment.Id
            // A truck that already arrived is left out: "on the way to Dhaka" would come too late.
            where shipment.DispatchedAt >= dispatchedSince
                && shipment.Status == ShipmentStatus.InTransit
                && delivery.Status == DeliveryStatus.Packed
            orderby shipment.DispatchedAt
            select new { delivery.Id, delivery.ContactPhone, delivery.DeliverySlot })
            .ToListAsync(cancellationToken);

        var result = new List<DeliveryOnTruckInfo>();
        foreach (var row in rows)
        {
            result.Add(new DeliveryOnTruckInfo(row.Id, row.ContactPhone, row.DeliverySlot.ToString()));
        }

        return result;
    }

    public async Task<List<DeliveredAtHubInfo>> ListDeliveredBetweenAsync(
        DateTimeOffset from, DateTimeOffset toExclusive, CancellationToken cancellationToken)
    {
        var deliveries = await _db.Deliveries
            .AsNoTracking()
            .Include(d => d.Lines)
            .Where(d => d.Status == DeliveryStatus.Delivered && d.DeliveredAt >= from && d.DeliveredAt < toExclusive)
            .ToListAsync(cancellationToken);

        var result = new List<DeliveredAtHubInfo>();
        foreach (var delivery in deliveries)
        {
            var lines = delivery.Lines.Select(line => new AcceptedLineInfo(line.ProductId, line.AcceptedQuantity ?? 0)).ToList();
            result.Add(new DeliveredAtHubInfo(delivery.Id, delivery.HubId, lines));
        }

        return result;
    }

    public async Task<List<DeliveryPlaceInfo>> ListPlacesAsync(IReadOnlyCollection<Guid> deliveryIds, CancellationToken cancellationToken)
    {
        return await _db.Deliveries
            .AsNoTracking()
            .Where(d => deliveryIds.Contains(d.Id))
            .Select(d => new DeliveryPlaceInfo(d.Id, d.CycleId, d.HubId))
            .ToListAsync(cancellationToken);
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

    public async Task<List<DeliveredOrderDetailsInfo>> ListDeliveredForCycleAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var deliveries = await _db.Deliveries
            .AsNoTracking()
            .Include(d => d.Lines)
            .Where(d => d.CycleId == cycleId && d.Status == DeliveryStatus.Delivered)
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

    public async Task<List<OrderDeliveryInfo>> ListForOrdersAsync(IReadOnlyCollection<Guid> orderIds, CancellationToken cancellationToken)
    {
        var deliveries = await _db.Deliveries
            .AsNoTracking()
            .Include(d => d.Lines)
            .Where(d => orderIds.Contains(d.OrderId))
            .ToListAsync(cancellationToken);

        var result = new List<OrderDeliveryInfo>();
        foreach (var delivery in deliveries)
        {
            var acceptedLines = new List<AcceptedLineInfo>();
            if (delivery.Status == DeliveryStatus.Delivered)
            {
                foreach (var line in delivery.Lines)
                {
                    acceptedLines.Add(new AcceptedLineInfo(line.ProductId, line.AcceptedQuantity ?? 0));
                }
            }

            result.Add(new OrderDeliveryInfo(
                delivery.OrderId,
                delivery.Id,
                ToProgress(delivery.Status),
                delivery.PackedAt,
                delivery.PickedUpAt,
                delivery.DeliveredAt,
                delivery.DeliveredTotal,
                delivery.DriverUserId,
                delivery.ReceiverName,
                acceptedLines));
        }

        return result;
    }

    // Other areas get their own enum, so Fulfillment can rename or add statuses without breaking them.
    private static DeliveryProgress ToProgress(DeliveryStatus status)
    {
        if (status == DeliveryStatus.Packed)
        {
            return DeliveryProgress.Packed;
        }
        if (status == DeliveryStatus.OutForDelivery)
        {
            return DeliveryProgress.OutForDelivery;
        }
        if (status == DeliveryStatus.Delivered)
        {
            return DeliveryProgress.Delivered;
        }
        return DeliveryProgress.Packing;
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
