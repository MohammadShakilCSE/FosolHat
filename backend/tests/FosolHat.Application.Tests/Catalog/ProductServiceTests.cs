using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Catalog.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Catalog;
using FosolHat.Domain.Common;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Catalog;

public class ProductServiceTests
{
    private readonly IProductRepository _productRepository = Substitute.For<IProductRepository>();
    private readonly ICategoryRepository _categoryRepository = Substitute.For<ICategoryRepository>();
    private readonly ICatalogUnitOfWork _unitOfWork = Substitute.For<ICatalogUnitOfWork>();
    private readonly IProductImageStorage _imageStorage = Substitute.For<IProductImageStorage>();
    private readonly ProductService _productService;

    // The first bytes of real image files: enough for the format check.
    private static readonly byte[] PngStart = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];
    private static readonly byte[] JpegStart = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0];

    public ProductServiceTests()
    {
        _productService = new ProductService(_productRepository, _categoryRepository, _unitOfWork, _imageStorage, new FakeImageSanitizer());
    }

    private Product AddExistingProduct()
    {
        var product = new Product("টমেটো", "Tomato", Guid.NewGuid(), ProductUnit.Kg);
        _productRepository.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        return product;
    }

    [Fact]
    public async Task SetImage_stores_a_png_saves_and_returns_its_url()
    {
        var product = AddExistingProduct();
        _imageStorage.SaveAsync(product.Id, Arg.Any<byte[]>(), ".png", Arg.Any<CancellationToken>()).Returns("new.png");
        _imageStorage.GetUrl("new.png").Returns("http://localhost:5080/uploads/products/new.png");

        var result = await _productService.SetImageAsync(product.Id, new MemoryStream(PngStart), CancellationToken.None);

        Assert.Equal("new.png", product.ImageFileName);
        Assert.Equal("http://localhost:5080/uploads/products/new.png", result.ImageUrl);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetImage_deletes_the_old_photo_after_saving_the_new_one()
    {
        var product = AddExistingProduct();
        product.SetImage("old.jpg");
        _imageStorage.SaveAsync(product.Id, Arg.Any<byte[]>(), ".jpg", Arg.Any<CancellationToken>()).Returns("new.jpg");

        await _productService.SetImageAsync(product.Id, new MemoryStream(JpegStart), CancellationToken.None);

        Assert.Equal("new.jpg", product.ImageFileName);
        await _imageStorage.Received(1).DeleteAsync("old.jpg", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetImage_rejects_a_file_that_is_not_an_image()
    {
        var product = AddExistingProduct();
        var textFile = new MemoryStream("this is not a photo"u8.ToArray());

        var error = await Assert.ThrowsAsync<BadRequestException>(
            () => _productService.SetImageAsync(product.Id, textFile, CancellationToken.None));

        Assert.Equal("product.image_invalid", error.Code);
        await _imageStorage.DidNotReceive().SaveAsync(Arg.Any<Guid>(), Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetImage_rejects_a_photo_over_5_MB()
    {
        var product = AddExistingProduct();
        var bigPhoto = new byte[ImageFormat.MaxSizeInBytes + 1];
        PngStart.CopyTo(bigPhoto, 0);

        var error = await Assert.ThrowsAsync<BadRequestException>(
            () => _productService.SetImageAsync(product.Id, new MemoryStream(bigPhoto), CancellationToken.None));

        Assert.Equal("product.image_too_large", error.Code);
    }

    [Fact]
    public async Task SetImage_for_a_missing_product_returns_not_found()
    {
        var error = await Assert.ThrowsAsync<NotFoundException>(
            () => _productService.SetImageAsync(Guid.NewGuid(), new MemoryStream(PngStart), CancellationToken.None));

        Assert.Equal("product.not_found", error.Code);
    }

    [Fact]
    public async Task RemoveImage_clears_the_photo_and_deletes_the_file()
    {
        var product = AddExistingProduct();
        product.SetImage("old.jpg");

        var result = await _productService.RemoveImageAsync(product.Id, CancellationToken.None);

        Assert.Null(product.ImageFileName);
        Assert.Null(result.ImageUrl);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _imageStorage.Received(1).DeleteAsync("old.jpg", Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Format_check_recognises_webp()
    {
        var webpStart = "RIFF\0\0\0\0WEBPVP8 "u8.ToArray();

        Assert.Equal(".webp", ImageFormat.DetectExtension(webpStart));
    }

    [Fact]
    public async Task Create_in_a_missing_category_returns_not_found()
    {
        var request = new SaveProductRequest("টমেটো", "Tomato", Guid.NewGuid(), ProductUnit.Kg);

        var error = await Assert.ThrowsAsync<NotFoundException>(
            () => _productService.CreateAsync(request, CancellationToken.None));

        Assert.Equal("category.not_found", error.Code);
        _productRepository.DidNotReceive().Add(Arg.Any<Product>());
    }

    [Fact]
    public async Task Deactivate_marks_the_product_inactive_and_saves()
    {
        var product = new Product("টমেটো", "Tomato", Guid.NewGuid(), ProductUnit.Kg);
        _productRepository.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        await _productService.DeactivateAsync(product.Id, CancellationToken.None);

        Assert.False(product.IsActive);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
