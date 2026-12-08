using FosolHat.Application.Catalog.Dtos;
using FosolHat.Domain.Catalog;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Catalog.Services;

public class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _categoryRepository;
    private readonly ICatalogUnitOfWork _unitOfWork;

    public CategoryService(ICategoryRepository categoryRepository, ICatalogUnitOfWork unitOfWork)
    {
        _categoryRepository = categoryRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<List<CategoryDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var categories = await _categoryRepository.ListAsync(cancellationToken);
        return categories.Select(CategoryDto.From).ToList();
    }

    public async Task<CategoryDto> GetAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        var category = await LoadCategoryAsync(categoryId, cancellationToken);
        return CategoryDto.From(category);
    }

    public async Task<CategoryDto> CreateAsync(SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        await EnsureNameIsFreeAsync(request.NameEn, exceptCategoryId: null, cancellationToken);

        var category = new Category(request.NameBn, request.NameEn, request.SortOrder);

        _categoryRepository.Add(category);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return CategoryDto.From(category);
    }

    public async Task<CategoryDto> UpdateAsync(Guid categoryId, SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await LoadCategoryAsync(categoryId, cancellationToken);
        await EnsureNameIsFreeAsync(request.NameEn, exceptCategoryId: categoryId, cancellationToken);

        category.Update(request.NameBn, request.NameEn, request.SortOrder);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return CategoryDto.From(category);
    }

    private async Task<Category> LoadCategoryAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        var category = await _categoryRepository.GetByIdAsync(categoryId, cancellationToken);

        if (category == null)
        {
            throw new NotFoundException("category.not_found", $"Category {categoryId} was not found.");
        }

        return category;
    }

    private async Task EnsureNameIsFreeAsync(string nameEn, Guid? exceptCategoryId, CancellationToken cancellationToken)
    {
        var nameTaken = await _categoryRepository.NameExistsAsync(nameEn, exceptCategoryId, cancellationToken);

        if (nameTaken)
        {
            throw new BusinessRuleException("category.name_taken", $"A category named '{nameEn.Trim()}' already exists.");
        }
    }
}
