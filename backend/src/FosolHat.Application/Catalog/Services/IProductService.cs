using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Common;

namespace FosolHat.Application.Catalog.Services;

/// <summary>
/// Use cases for the product master list. Called by controllers (and later by background jobs).
/// Throws <see cref="FosolHat.Application.Common.NotFoundException"/> when a product or category does not exist.
/// </summary>
public interface IProductService
{
    /// <summary>Products ordered by English name, optionally filtered by category. Inactive products only when asked.</summary>
    Task<List<ProductDto>> GetAllAsync(Guid? categoryId, bool includeInactive, CancellationToken cancellationToken);

    /// <summary>One product, active or not.</summary>
    Task<ProductDto> GetAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Creates an active product in an existing category.</summary>
    Task<ProductDto> CreateAsync(SaveProductRequest request, CancellationToken cancellationToken);

    /// <summary>Changes names, category and unit. The new category must exist.</summary>
    Task<ProductDto> UpdateAsync(Guid productId, SaveProductRequest request, CancellationToken cancellationToken);

    /// <summary>Hides the product from buyers. Safe to call on an already inactive product.</summary>
    Task DeactivateAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Makes the product available again. Safe to call on an already active product.</summary>
    Task ActivateAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores a new product photo and removes the old one. Accepts JPEG, PNG or WebP up to
    /// <see cref="ImageFormat.MaxSizeInBytes"/>; otherwise throws
    /// <see cref="FosolHat.Application.Common.BadRequestException"/> (<c>product.image_invalid</c> or <c>product.image_too_large</c>).
    /// </summary>
    Task<ProductDto> SetImageAsync(Guid productId, Stream image, CancellationToken cancellationToken);

    /// <summary>Removes the product photo. Safe to call when the product has none.</summary>
    Task<ProductDto> RemoveImageAsync(Guid productId, CancellationToken cancellationToken);
}
