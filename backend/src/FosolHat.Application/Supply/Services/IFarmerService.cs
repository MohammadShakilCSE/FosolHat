using FosolHat.Application.Supply.Dtos;

namespace FosolHat.Application.Supply.Services;

/// <summary>Ops and admins manage the farmers of every hub.</summary>
public interface IFarmerService
{
    /// <summary>Farmers ordered by name (at most 500), filtered by hub and search text when given.</summary>
    Task<List<FarmerDto>> GetAllAsync(Guid? hubId, string? search, bool includeInactive, CancellationToken cancellationToken);

    /// <summary>One farmer. Throws 404 <c>farmer.not_found</c>.</summary>
    Task<FarmerDto> GetAsync(Guid farmerId, CancellationToken cancellationToken);

    /// <summary>Registers a farmer at an active hub. Throws 404 <c>hub.not_found</c>, 409 <c>hub.inactive</c>, <c>farmer.phone_taken</c>.</summary>
    Task<FarmerDto> CreateAsync(SaveFarmerRequest request, CancellationToken cancellationToken);

    /// <summary>Changes a farmer's details, and moves them to another (active) hub if the hub changed.</summary>
    Task<FarmerDto> UpdateAsync(Guid farmerId, SaveFarmerRequest request, CancellationToken cancellationToken);

    /// <summary>Marks the farmer as no longer supplying us. Never deleted: harvests and payouts point to them.</summary>
    Task DeactivateAsync(Guid farmerId, CancellationToken cancellationToken);

    /// <summary>Marks the farmer as supplying again.</summary>
    Task ActivateAsync(Guid farmerId, CancellationToken cancellationToken);

    /// <summary>The products that can be chosen as crops: every active product, ordered by English name.</summary>
    Task<List<CropProductDto>> GetCropProductsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Adds a crop to the farmer, or changes its weekly quantity. Throws 404 <c>farmer.not_found</c>, <c>product.not_found</c>;
    /// 409 <c>farmer.too_many_crops</c>, <c>farmer_crop.invalid_quantity</c>, <c>farmer_crop.whole_units_only</c>.
    /// </summary>
    Task<FarmerDto> SetCropAsync(Guid farmerId, Guid productId, SaveFarmerCropRequest request, CancellationToken cancellationToken);

    /// <summary>Removes a crop. Throws 404 <c>farmer.not_found</c>, 409 <c>farmer_crop.not_found</c>.</summary>
    Task<FarmerDto> RemoveCropAsync(Guid farmerId, Guid productId, CancellationToken cancellationToken);
}
