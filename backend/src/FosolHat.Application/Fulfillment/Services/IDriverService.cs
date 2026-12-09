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

    /// <summary>The driver takes the packed crates. Throws BusinessRuleException (delivery.not_packed).</summary>
    Task<DeliveryDto> PickUpAsync(Guid deliveryId, CancellationToken cancellationToken);

    /// <summary>
    /// Hands the delivery over with the accepted quantity of every product. Throws BusinessRuleException
    /// (delivery.not_out_for_delivery, delivery.receiver_required, delivery.line_missing, delivery_line.not_found,
    /// delivery_line.invalid_quantity, delivery_line.whole_units_only).
    /// </summary>
    Task<DeliveryDto> CompleteAsync(Guid deliveryId, CompleteDeliveryRequest request, CancellationToken cancellationToken);
}
