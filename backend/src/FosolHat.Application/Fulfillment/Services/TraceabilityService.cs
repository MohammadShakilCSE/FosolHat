using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;

namespace FosolHat.Application.Fulfillment.Services;

public class TraceabilityService : ITraceabilityService
{
    private readonly IDeliveryRepository _deliveryRepository;
    private readonly IHarvestSourceLookup _harvestSourceLookup;

    public TraceabilityService(IDeliveryRepository deliveryRepository, IHarvestSourceLookup harvestSourceLookup)
    {
        _deliveryRepository = deliveryRepository;
        _harvestSourceLookup = harvestSourceLookup;
    }

    public async Task<DeliverySourcesDto> GetSourcesAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await _deliveryRepository.GetByIdAsync(deliveryId, cancellationToken);
        if (delivery == null)
        {
            throw new NotFoundException("delivery.not_found", "There is no delivery with this id.");
        }

        // Produce reaches a buyer through the hub that packed their delivery, so only that hub's harvest can be in it.
        var sources = new List<HarvestSourceInfo>();
        if (delivery.HubId != null)
        {
            var productIds = delivery.Lines.Select(line => line.ProductId).ToList();
            sources = await _harvestSourceLookup.ListSourcesAsync(delivery.CycleId, delivery.HubId.Value, productIds, cancellationToken);
        }

        var products = new List<ProductSourcesDto>();
        foreach (var line in delivery.Lines)
        {
            var farmers = new List<HarvestSourceDto>();
            foreach (var source in sources.Where(s => s.ProductId == line.ProductId))
            {
                farmers.Add(new HarvestSourceDto(
                    source.FarmerId, source.FarmerName, source.FarmerPhone, source.Village, source.GradeAQuantity,
                    source.GradeBQuantity, source.LastWeighedAt, source.AllocationId, source.PhotoHarvestLogId));
            }

            products.Add(new ProductSourcesDto(line.ProductId, line.ProductNameBn, line.ProductNameEn, line.Unit, farmers));
        }

        return new DeliverySourcesDto(delivery.Id, delivery.HubId, products);
    }
}
