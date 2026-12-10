using FosolHat.Domain.Common;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Domain.Fulfillment;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Fulfillment;

public class DeliveryRepository : IDeliveryRepository
{
    private readonly FulfillmentDbContext _db;

    public DeliveryRepository(FulfillmentDbContext db)
    {
        _db = db;
    }

    public async Task<Delivery?> GetByIdAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        return await _db.Deliveries
            .Include(d => d.Lines)
            .Include(d => d.Crates)
            .FirstOrDefaultAsync(d => d.Id == deliveryId, cancellationToken);
    }

    public async Task<List<Delivery>> ListAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken)
    {
        var query = _db.Deliveries
            .AsNoTracking()
            .Include(d => d.Lines)
            .Include(d => d.Crates)
            .Where(d => d.CycleId == cycleId);

        if (hubId != null)
        {
            query = query.Where(d => d.HubId == hubId);
        }

        // Slots are stored as text, so sorting on the column would put "Afternoon" first: sort Morning first explicitly.
        return await query
            .OrderBy(d => d.DeliverySlot == DeliverySlot.Morning ? 0 : 1)
            .ThenBy(d => d.Area)
            .ThenBy(d => d.OrganizationName)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Delivery>> ListForDriverAsync(Guid driverUserId, DateTimeOffset deliveredSince, CancellationToken cancellationToken)
    {
        return await _db.Deliveries
            .AsNoTracking()
            .Include(d => d.Lines)
            .Include(d => d.Crates)
            .Where(d => d.DriverUserId == driverUserId)
            .Where(d => d.Status != DeliveryStatus.Delivered || d.DeliveredAt >= deliveredSince)
            // Morning stops first: the route follows the day (sorted explicitly, the column is text).
            .OrderBy(d => d.DeliverySlot == DeliverySlot.Morning ? 0 : 1)
            .ThenBy(d => d.Area)
            .ThenBy(d => d.OrganizationName)
            .ToListAsync(cancellationToken);
    }

    public async Task<HashSet<Guid>> ListOrderIdsAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var orderIds = await _db.Deliveries
            .Where(d => d.CycleId == cycleId)
            .Select(d => d.OrderId)
            .ToListAsync(cancellationToken);

        return orderIds.ToHashSet();
    }

    public async Task<bool> IsCrateInUseAsync(Guid cycleId, string qrCode, Guid exceptDeliveryId, CancellationToken cancellationToken)
    {
        return await _db.Deliveries
            .Where(d => d.CycleId == cycleId && d.Id != exceptDeliveryId)
            .AnyAsync(d => d.Crates.Any(c => c.QrCode == qrCode), cancellationToken);
    }

    public async Task<Delivery?> FindByCrateCodeAsync(Guid cycleId, string qrCode, CancellationToken cancellationToken)
    {
        return await _db.Deliveries
            .Include(d => d.Lines)
            .Include(d => d.Crates)
            .FirstOrDefaultAsync(d => d.CycleId == cycleId && d.Crates.Any(c => c.QrCode == qrCode), cancellationToken);
    }

    public async Task<Guid?> FindLatestCycleIdForHubAsync(Guid hubId, CancellationToken cancellationToken)
    {
        return await _db.Deliveries
            .Where(d => d.HubId == hubId)
            .OrderByDescending(d => d.CreatedAt)
            .Select(d => (Guid?)d.CycleId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<Delivery>> ListByShipmentsAsync(IReadOnlyCollection<Guid> shipmentIds, CancellationToken cancellationToken)
    {
        return await _db.Deliveries
            .AsNoTracking()
            .Include(d => d.Crates)
            .Where(d => d.ShipmentId != null && shipmentIds.Contains(d.ShipmentId.Value))
            .OrderBy(d => d.Area)
            .ThenBy(d => d.OrganizationName)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> CountByShipmentAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        return await _db.Deliveries.CountAsync(d => d.ShipmentId == shipmentId, cancellationToken);
    }

    public async Task<List<Delivery>> ListPackedNotShippedAsync(Guid cycleId, Guid hubId, CancellationToken cancellationToken)
    {
        return await _db.Deliveries
            .Include(d => d.Lines)
            .Include(d => d.Crates)
            .Where(d => d.CycleId == cycleId && d.HubId == hubId)
            .Where(d => d.Status == DeliveryStatus.Packed && d.ShipmentId == null)
            .ToListAsync(cancellationToken);
    }

    public void Add(Delivery delivery)
    {
        _db.Deliveries.Add(delivery);
    }
}
