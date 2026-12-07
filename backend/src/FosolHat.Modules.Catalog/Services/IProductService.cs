using FosolHat.Modules.Catalog.Dtos;

namespace FosolHat.Modules.Catalog.Services;

public interface IProductService
{
    Task<List<ProductDto>> GetAllAsync(Guid? categoryId, bool includeInactive, CancellationToken cancellationToken);

    Task<ProductDto> GetAsync(Guid productId, CancellationToken cancellationToken);

    Task<ProductDto> CreateAsync(SaveProductRequest request, CancellationToken cancellationToken);

    Task<ProductDto> UpdateAsync(Guid productId, SaveProductRequest request, CancellationToken cancellationToken);

    Task DeactivateAsync(Guid productId, CancellationToken cancellationToken);

    Task ActivateAsync(Guid productId, CancellationToken cancellationToken);
}
