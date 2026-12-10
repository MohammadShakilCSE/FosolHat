using FosolHat.Application.Fulfillment.Dtos;

namespace FosolHat.Application.Fulfillment.Services;

/// <summary>
/// Ops: traces a delivery's products back to the farmers who brought them to the hub (for example to follow up a
/// complaint about quality).
/// </summary>
public interface ITraceabilityService
{
    /// <summary>
    /// For each product of the delivery: the farmers whose harvest of it was accepted at the delivery's hub that week.
    /// Throws NotFoundException (delivery.not_found).
    /// </summary>
    Task<DeliverySourcesDto> GetSourcesAsync(Guid deliveryId, CancellationToken cancellationToken);
}
