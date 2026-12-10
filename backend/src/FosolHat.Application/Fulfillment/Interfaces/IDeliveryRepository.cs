using FosolHat.Domain.Fulfillment;

namespace FosolHat.Application.Fulfillment.Interfaces;

/// <summary>Loads and stores deliveries, with their lines and crates.</summary>
public interface IDeliveryRepository
{
    /// <summary>The delivery with its lines and crates, tracked for changes; or null.</summary>
    Task<Delivery?> GetByIdAsync(Guid deliveryId, CancellationToken cancellationToken);

    /// <summary>A cycle's deliveries (optionally one hub's), ordered by area and buyer name.</summary>
    Task<List<Delivery>> ListAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken);

    /// <summary>
    /// The driver's deliveries that aren't delivered yet, plus those delivered after <paramref name="deliveredSince"/>,
    /// ordered by area and buyer name.
    /// </summary>
    Task<List<Delivery>> ListForDriverAsync(Guid driverUserId, DateTimeOffset deliveredSince, CancellationToken cancellationToken);

    /// <summary>The ids of the orders of this cycle that already have a delivery.</summary>
    Task<HashSet<Guid>> ListOrderIdsAsync(Guid cycleId, CancellationToken cancellationToken);

    /// <summary>True if another delivery of the cycle already has a crate with this code.</summary>
    Task<bool> IsCrateInUseAsync(Guid cycleId, string qrCode, Guid exceptDeliveryId, CancellationToken cancellationToken);

    /// <summary>The cycle's delivery with a crate of this code (stored form), with its lines and crates, tracked; or null.</summary>
    Task<Delivery?> FindByCrateCodeAsync(Guid cycleId, string qrCode, CancellationToken cancellationToken);

    /// <summary>The cycle of the hub's most recently created delivery, or null if the hub has none.</summary>
    Task<Guid?> FindLatestCycleIdForHubAsync(Guid hubId, CancellationToken cancellationToken);

    /// <summary>The deliveries loaded on these shipments, with their crates (read-only), ordered by area and buyer name.</summary>
    Task<List<Delivery>> ListByShipmentsAsync(IReadOnlyCollection<Guid> shipmentIds, CancellationToken cancellationToken);

    /// <summary>How many deliveries are loaded on this shipment.</summary>
    Task<int> CountByShipmentAsync(Guid shipmentId, CancellationToken cancellationToken);

    /// <summary>The hub's packed deliveries of the cycle that aren't on a truck yet, tracked for changes.</summary>
    Task<List<Delivery>> ListPackedNotShippedAsync(Guid cycleId, Guid hubId, CancellationToken cancellationToken);

    void Add(Delivery delivery);
}
