using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Domain.Catalog;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Catalog.Services;

public class ProductService : IProductService
{
    private readonly IProductRepository _productRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly ICatalogUnitOfWork _unitOfWork;
    private readonly IProductImageStorage _imageStorage;
    private readonly IImageSanitizer _imageSanitizer;

    public ProductService(
        IProductRepository productRepository,
        ICategoryRepository categoryRepository,
        ICatalogUnitOfWork unitOfWork,
        IProductImageStorage imageStorage,
        IImageSanitizer imageSanitizer)
    {
        _productRepository = productRepository;
        _categoryRepository = categoryRepository;
        _unitOfWork = unitOfWork;
        _imageStorage = imageStorage;
        _imageSanitizer = imageSanitizer;
    }

    public async Task<List<ProductDto>> GetAllAsync(Guid? categoryId, bool includeInactive, CancellationToken cancellationToken)
    {
        var products = await _productRepository.ListAsync(categoryId, includeInactive, cancellationToken);
        return products.Select(ToDto).ToList();
    }

    public async Task<ProductDto> GetAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(productId, cancellationToken);
        return ToDto(product);
    }

    public async Task<ProductDto> CreateAsync(SaveProductRequest request, CancellationToken cancellationToken)
    {
        await EnsureCategoryExistsAsync(request.CategoryId, cancellationToken);

        var product = new Product(request.NameBn, request.NameEn, request.CategoryId, request.Unit);

        _productRepository.Add(product);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ToDto(product);
    }

    public async Task<ProductDto> UpdateAsync(Guid productId, SaveProductRequest request, CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(productId, cancellationToken);
        await EnsureCategoryExistsAsync(request.CategoryId, cancellationToken);

        product.Update(request.NameBn, request.NameEn, request.CategoryId, request.Unit);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ToDto(product);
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

    public async Task<ProductDto> SetImageAsync(Guid productId, Stream image, CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(productId, cancellationToken);

        var content = await ReadImageAsync(image, cancellationToken);

        // Product photos are public on the website: only a clean copy is saved (no hidden content, no metadata).
        var cleanImage = _imageSanitizer.Clean(content);
        if (cleanImage == null)
        {
            throw new BadRequestException("product.image_invalid", "The photo must be a JPEG, PNG or WebP image.");
        }

        var oldFileName = product.ImageFileName;
        var newFileName = await _imageStorage.SaveAsync(product.Id, cleanImage.Content, cleanImage.Extension, cancellationToken);

        product.SetImage(newFileName);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Only now that the database points to the new photo is it safe to delete the old one.
        if (oldFileName != null)
        {
            await _imageStorage.DeleteAsync(oldFileName, cancellationToken);
        }

        return ToDto(product);
    }

    public async Task<ProductDto> RemoveImageAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(productId, cancellationToken);

        var oldFileName = product.ImageFileName;
        if (oldFileName == null)
        {
            return ToDto(product);
        }

        product.RemoveImage();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _imageStorage.DeleteAsync(oldFileName, cancellationToken);

        return ToDto(product);
    }

    private ProductDto ToDto(Product product)
    {
        string? imageUrl = null;
        if (product.ImageFileName != null)
        {
            imageUrl = _imageStorage.GetUrl(product.ImageFileName);
        }

        return ProductDto.From(product, imageUrl);
    }

    private static async Task<byte[]> ReadImageAsync(Stream image, CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        await image.CopyToAsync(memory, cancellationToken);

        if (memory.Length > ImageFormat.MaxSizeInBytes)
        {
            throw new BadRequestException("product.image_too_large", "The photo must be 5 MB or smaller.");
        }

        return memory.ToArray();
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
