using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Domain.Fulfillment;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Fulfillment;

public class ShipmentRepository : IShipmentRepository
{
    private readonly FulfillmentDbContext _db;

    public ShipmentRepository(FulfillmentDbContext db)
    {
        _db = db;
    }

    public async Task<Shipment?> GetByIdAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        return await _db.Shipments.FirstOrDefaultAsync(s => s.Id == shipmentId, cancellationToken);
    }

    public async Task<List<Shipment>> ListAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken)
    {
        var query = _db.Shipments.AsNoTracking().Where(s => s.CycleId == cycleId);

        if (hubId != null)
        {
            query = query.Where(s => s.HubId == hubId);
        }

        return await query.OrderBy(s => s.CreatedAt).ToListAsync(cancellationToken);
    }

    public async Task<List<Shipment>> ListByIdsAsync(IReadOnlyCollection<Guid> shipmentIds, CancellationToken cancellationToken)
    {
        return await _db.Shipments
            .AsNoTracking()
            .Where(s => shipmentIds.Contains(s.Id))
            .ToListAsync(cancellationToken);
    }

    public void Add(Shipment shipment)
    {
        _db.Shipments.Add(shipment);
    }

    public void Remove(Shipment shipment)
    {
        _db.Shipments.Remove(shipment);
    }
}
