using FosolHat.Application.Supply.Dtos;

namespace FosolHat.Application.Supply.Services;

/// <summary>
/// What a logged-in hub agent does in the field: see their hub, register and update its farmers,
/// see what each farmer supplies this week, and log the harvest.
/// Every method throws 403 <c>field.no_hub</c> if the agent hasn't been added to a hub yet.
/// </summary>
public interface IFieldService
{
    /// <summary>The hub the agent works at.</summary>
    Task<HubDto> GetMyHubAsync(CancellationToken cancellationToken);

    /// <summary>The hub's farmers (active and not), ordered by name, filtered by a search text when given.</summary>
    Task<List<FarmerDto>> GetMyFarmersAsync(string? search, CancellationToken cancellationToken);

    /// <summary>Registers a farmer at the agent's hub. Throws 409 <c>hub.inactive</c>, <c>farmer.phone_taken</c>.</summary>
    Task<FarmerDto> RegisterFarmerAsync(SaveFieldFarmerRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Changes a farmer of the agent's hub. Throws 404 <c>farmer.not_found</c>, 403 <c>farmer.not_in_your_hub</c>,
    /// 409 <c>farmer.phone_taken</c>.
    /// </summary>
    Task<FarmerDto> UpdateFarmerAsync(Guid farmerId, SaveFieldFarmerRequest request, CancellationToken cancellationToken);

    /// <summary>The products that can be chosen as crops: every active product, ordered by English name.</summary>
    Task<List<CropProductDto>> GetCropProductsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Adds a crop to a farmer of the agent's hub, or changes its weekly quantity. Throws 404 <c>farmer.not_found</c>,
    /// <c>product.not_found</c>; 403 <c>farmer.not_in_your_hub</c>; 409 <c>farmer.too_many_crops</c>,
    /// <c>farmer_crop.invalid_quantity</c>, <c>farmer_crop.whole_units_only</c>.
    /// </summary>
    Task<FarmerDto> SetCropAsync(Guid farmerId, Guid productId, SaveFarmerCropRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Removes a crop of a farmer of the agent's hub. Throws 404 <c>farmer.not_found</c>, 403 <c>farmer.not_in_your_hub</c>,
    /// 409 <c>farmer_crop.not_found</c>.
    /// </summary>
    Task<FarmerDto> RemoveCropAsync(Guid farmerId, Guid productId, CancellationToken cancellationToken);

    /// <summary>
    /// The hub's allocations for this cycle, with their harvest so far. Without a cycle: the cycle of the hub's most recently
    /// planned allocation (empty if there is none).
    /// </summary>
    Task<List<AllocationDto>> GetMyAllocationsAsync(Guid? cycleId, CancellationToken cancellationToken);

    /// <summary>
    /// Logs one weighing for an allocation of the agent's hub. Sending the same log id again does nothing.
    /// Throws 404 <c>allocation.not_found</c>, 403 <c>allocation.not_in_your_hub</c>, 400 <c>harvest_log.id_required</c>,
    /// 409 <c>harvest_log.id_taken</c>, <c>harvest_log.invalid_quantity</c>, <c>harvest_log.whole_units_only</c>,
    /// <c>harvest_log.not_found</c>, <c>harvest_log.already_replaced</c>.
    /// </summary>
    Task<AllocationDto> LogHarvestAsync(Guid allocationId, LogHarvestRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Adds (or replaces) the photo of a weighing of the agent's hub. Throws 404 <c>allocation.not_found</c>,
    /// 403 <c>allocation.not_in_your_hub</c>, 400 <c>harvest_log.photo_too_large</c>, <c>harvest_log.photo_invalid</c>,
    /// 409 <c>harvest_log.not_found</c>, <c>harvest_log.already_replaced</c>.
    /// </summary>
    Task<AllocationDto> AddHarvestPhotoAsync(Guid allocationId, Guid harvestLogId, Stream photo, CancellationToken cancellationToken);

    /// <summary>
    /// The photo of a weighing of the agent's hub. Throws 404 <c>allocation.not_found</c>, <c>harvest_log.not_found</c>,
    /// <c>harvest_log.no_photo</c>, 403 <c>allocation.not_in_your_hub</c>.
    /// </summary>
    Task<HarvestPhoto> GetHarvestPhotoAsync(Guid allocationId, Guid harvestLogId, CancellationToken cancellationToken);
}
