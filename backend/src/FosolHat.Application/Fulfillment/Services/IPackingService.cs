using FosolHat.Application.Fulfillment.Dtos;

namespace FosolHat.Application.Fulfillment.Services;

/// <summary>
/// Hub agents: pack the deliveries assigned to their hub into crates.
/// Every method throws ForbiddenException (field.no_hub) when the agent isn't at a hub, and for a delivery:
/// NotFoundException (delivery.not_found) and ForbiddenException (delivery.not_in_your_hub).
/// </summary>
public interface IPackingService
{
    /// <summary>
    /// The hub's deliveries for a cycle. Without a cycle: the cycle of the hub's most recent delivery (an empty list if none).
    /// </summary>
    Task<List<DeliveryDto>> GetPackingListAsync(Guid? cycleId, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a scanned crate. Throws BusinessRuleException (crate.invalid_code, crate.already_added, crate.in_use, delivery.already_packed).
    /// </summary>
    Task<DeliveryDto> AddCrateAsync(Guid deliveryId, AddCrateRequest request, CancellationToken cancellationToken);

    /// <summary>Removes a crate. Throws BusinessRuleException (crate.not_found, delivery.already_packed).</summary>
    Task<DeliveryDto> RemoveCrateAsync(Guid deliveryId, string qrCode, CancellationToken cancellationToken);

    /// <summary>Packing is done. Throws BusinessRuleException (delivery.no_crates, delivery.already_packed).</summary>
    Task<DeliveryDto> MarkPackedAsync(Guid deliveryId, CancellationToken cancellationToken);

    /// <summary>
    /// Back to packing before the driver picks it up. Throws BusinessRuleException (delivery.not_packed, delivery.on_shipment).
    /// </summary>
    Task<DeliveryDto> ReopenAsync(Guid deliveryId, CancellationToken cancellationToken);
}
