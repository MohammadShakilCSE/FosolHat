using FosolHat.Application.Supply.Dtos;

namespace FosolHat.Application.Supply.Services;

/// <summary>Ops plan each week's supply: how much of each product each farmer brings.</summary>
public interface IAllocationService
{
    /// <summary>The cycle's allocations with their harvest so far, only this hub's when given.</summary>
    Task<List<AllocationDto>> GetAllAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken);

    /// <summary>
    /// Plans what a farmer supplies, at the week's farmer price. Throws 404 <c>cycle.not_found</c>, <c>farmer.not_found</c>;
    /// 409 <c>farmer.inactive</c>, <c>hub.inactive</c>, <c>allocation.not_priced</c>, <c>allocation.already_exists</c>,
    /// <c>allocation.invalid_quantity</c>, <c>allocation.whole_units_only</c>.
    /// </summary>
    Task<AllocationDto> CreateAsync(CreateAllocationRequest request, CancellationToken cancellationToken);

    /// <summary>Changes the planned quantity. Throws 404 <c>allocation.not_found</c>.</summary>
    Task<AllocationDto> UpdateAsync(Guid allocationId, ChangeAllocationRequest request, CancellationToken cancellationToken);

    /// <summary>Deletes an allocation that has no harvest yet. Throws 409 <c>allocation.has_harvest</c>.</summary>
    Task DeleteAsync(Guid allocationId, CancellationToken cancellationToken);

    /// <summary>
    /// The photo of a weighing. Throws 404 <c>allocation.not_found</c>, <c>harvest_log.not_found</c>, <c>harvest_log.no_photo</c>.
    /// </summary>
    Task<HarvestPhoto> GetHarvestPhotoAsync(Guid allocationId, Guid harvestLogId, CancellationToken cancellationToken);
}
