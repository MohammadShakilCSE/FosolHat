using FosolHat.Application.Catalog.Dtos;
using FosolHat.Domain.Catalog;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Catalog.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Catalog;

public class ProductServiceTests
{
    private readonly IProductRepository _productRepository = Substitute.For<IProductRepository>();
    private readonly ICategoryRepository _categoryRepository = Substitute.For<ICategoryRepository>();
    private readonly ICatalogUnitOfWork _unitOfWork = Substitute.For<ICatalogUnitOfWork>();
    private readonly ProductService _productService;

    public ProductServiceTests()
    {
        _productService = new ProductService(_productRepository, _categoryRepository, _unitOfWork);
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
