using FosolHat.Modules.Catalog.Dtos;

namespace FosolHat.Modules.Catalog.Services;

public interface ICategoryService
{
    Task<List<CategoryDto>> GetAllAsync(CancellationToken cancellationToken);

    Task<CategoryDto> GetAsync(Guid categoryId, CancellationToken cancellationToken);

    Task<CategoryDto> CreateAsync(SaveCategoryRequest request, CancellationToken cancellationToken);

    Task<CategoryDto> UpdateAsync(Guid categoryId, SaveCategoryRequest request, CancellationToken cancellationToken);
}
