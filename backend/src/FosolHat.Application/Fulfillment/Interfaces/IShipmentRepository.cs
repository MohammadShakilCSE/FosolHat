using FosolHat.Domain.Fulfillment;

namespace FosolHat.Application.Fulfillment.Interfaces;

/// <summary>Loads and stores shipments (truck runs from a hub to Dhaka).</summary>
public interface IShipmentRepository
{
    /// <summary>The shipment, tracked for changes; or null.</summary>
    Task<Shipment?> GetByIdAsync(Guid shipmentId, CancellationToken cancellationToken);

    /// <summary>A cycle's shipments (optionally one hub's), oldest first.</summary>
    Task<List<Shipment>> ListAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken);

    /// <summary>The shipments with these ids (read-only).</summary>
    Task<List<Shipment>> ListByIdsAsync(IReadOnlyCollection<Guid> shipmentIds, CancellationToken cancellationToken);

    void Add(Shipment shipment);

    void Remove(Shipment shipment);
}
