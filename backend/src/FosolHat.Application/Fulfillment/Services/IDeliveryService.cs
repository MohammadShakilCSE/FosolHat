using FosolHat.Application.Fulfillment.Dtos;

namespace FosolHat.Application.Fulfillment.Services;

/// <summary>Ops: create the week's deliveries and choose who packs and drives each one.</summary>
public interface IDeliveryService
{
    /// <summary>A cycle's deliveries, optionally one hub's.</summary>
    Task<List<DeliveryDto>> GetAllAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken);

    /// <summary>
    /// Creates a delivery for every locked order of the cycle that doesn't have one yet (safe to run again).
    /// Throws NotFoundException (cycle.not_found).
    /// </summary>
    Task<GenerateDeliveriesResultDto> GenerateAsync(GenerateDeliveriesRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Chooses the packing hub and the driver. Throws NotFoundException (delivery.not_found, hub.not_found, delivery.driver_not_found)
    /// and BusinessRuleException (hub.inactive, delivery.driver_not_driver, delivery.already_packed, delivery.already_picked_up).
    /// </summary>
    Task<DeliveryDto> AssignAsync(Guid deliveryId, AssignDeliveryRequest request, CancellationToken cancellationToken);

    /// <summary>The driver's photo at the door. Throws NotFoundException (delivery.not_found, delivery.no_photo).</summary>
    Task<DeliveryPhoto> GetProofPhotoAsync(Guid deliveryId, CancellationToken cancellationToken);

    /// <summary>The active users with the Driver role, who can be chosen as drivers.</summary>
    Task<List<DriverDto>> ListDriversAsync(CancellationToken cancellationToken);
}
