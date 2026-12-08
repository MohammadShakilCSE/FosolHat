using FosolHat.Application.Catalog.Dtos;
using FosolHat.Domain.Catalog;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Catalog.Services;

public class ProductService : IProductService
{
    private readonly IProductRepository _productRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly ICatalogUnitOfWork _unitOfWork;

    public ProductService(
        IProductRepository productRepository,
        ICategoryRepository categoryRepository,
        ICatalogUnitOfWork unitOfWork)
    {
        _productRepository = productRepository;
        _categoryRepository = categoryRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<List<ProductDto>> GetAllAsync(Guid? categoryId, bool includeInactive, CancellationToken cancellationToken)
    {
        var products = await _productRepository.ListAsync(categoryId, includeInactive, cancellationToken);
        return products.Select(ProductDto.From).ToList();
    }

    public async Task<ProductDto> GetAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(productId, cancellationToken);
        return ProductDto.From(product);
    }

    public async Task<ProductDto> CreateAsync(SaveProductRequest request, CancellationToken cancellationToken)
    {
        await EnsureCategoryExistsAsync(request.CategoryId, cancellationToken);

        var product = new Product(request.NameBn, request.NameEn, request.CategoryId, request.Unit);

        _productRepository.Add(product);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductDto.From(product);
    }

    public async Task<ProductDto> UpdateAsync(Guid productId, SaveProductRequest request, CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(productId, cancellationToken);
        await EnsureCategoryExistsAsync(request.CategoryId, cancellationToken);

        product.Update(request.NameBn, request.NameEn, request.CategoryId, request.Unit);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductDto.From(product);
    }

    public async Task DeactivateAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(productId, cancellationToken);

        product.Deactivate();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ActivateAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(productId, cancellationToken);

        product.Activate();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<Product> LoadProductAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await _productRepository.GetByIdAsync(productId, cancellationToken);

        if (product == null)
        {
            throw new NotFoundException("product.not_found", $"Product {productId} was not found.");
        }

        return product;
    }

    private async Task EnsureCategoryExistsAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        var categoryExists = await _categoryRepository.ExistsAsync(categoryId, cancellationToken);

        if (!categoryExists)
        {
            throw new NotFoundException("category.not_found", $"Category {categoryId} was not found.");
        }
    }
}
