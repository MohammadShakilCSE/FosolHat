using FosolHat.Application.Fulfillment.Dtos;

namespace FosolHat.Application.Fulfillment.Services;

/// <summary>
/// Drivers: their route, picking up packed deliveries, and handing them over.
/// For a delivery, methods throw NotFoundException (delivery.not_found) and ForbiddenException (delivery.not_yours).
/// </summary>
public interface IDriverService
{
    /// <summary>The driver's deliveries that aren't delivered yet, plus those delivered in the last 12 hours.</summary>
    Task<List<DeliveryDto>> GetMyDeliveriesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The driver takes the packed crates (at the hub, or at the Dhaka depot after its truck arrived).
    /// Throws BusinessRuleException (delivery.not_packed, delivery.shipment_not_arrived).
    /// </summary>
    Task<DeliveryDto> PickUpAsync(Guid deliveryId, CancellationToken cancellationToken);

    /// <summary>
    /// Hands the delivery over with the accepted quantity of every product, and the GPS location if shared.
    /// Throws BadRequestException (delivery.location_incomplete) and BusinessRuleException
    /// (delivery.not_out_for_delivery, delivery.photo_required, delivery.invalid_location, delivery.receiver_required,
    /// delivery.line_missing, delivery_line.not_found, delivery_line.invalid_quantity, delivery_line.whole_units_only).
    /// </summary>
    Task<DeliveryDto> CompleteAsync(Guid deliveryId, CompleteDeliveryRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Adds (or replaces) the photo at the door, after pick-up. Throws BadRequestException (delivery.photo_too_large,
    /// delivery.photo_invalid) and BusinessRuleException (delivery.not_out_for_delivery).
    /// </summary>
    Task<DeliveryDto> AddProofPhotoAsync(Guid deliveryId, Stream photo, CancellationToken cancellationToken);

    /// <summary>The photo at the door of one of the driver's deliveries. Throws NotFoundException (delivery.no_photo).</summary>
    Task<DeliveryPhoto> GetProofPhotoAsync(Guid deliveryId, CancellationToken cancellationToken);
}
