using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Catalog.Services;
using FosolHat.Domain.Catalog;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Catalog;

public class CatalogServiceTests
{
    private readonly ICategoryRepository _categoryRepository = Substitute.For<ICategoryRepository>();
    private readonly IProductRepository _productRepository = Substitute.For<IProductRepository>();
    private readonly IProductImageStorage _imageStorage = Substitute.For<IProductImageStorage>();
    private readonly CatalogService _service;

    public CatalogServiceTests()
    {
        _service = new CatalogService(_categoryRepository, _productRepository, _imageStorage);
    }

    [Fact]
    public async Task Gives_products_with_a_photo_its_url_and_others_none()
    {
        var vegetables = new Category("সবজি", "Vegetables", sortOrder: 1);
        var tomato = new Product("টমেটো", "Tomato", vegetables.Id, ProductUnit.Kg);
        var potato = new Product("আলু", "Potato", vegetables.Id, ProductUnit.Kg);
        tomato.SetImage("tomato.jpg");
        _imageStorage.GetUrl("tomato.jpg").Returns("http://localhost:5080/uploads/products/tomato.jpg");

        _categoryRepository.ListAsync(Arg.Any<CancellationToken>()).Returns([vegetables]);
        _productRepository.ListAsync(null, false, Arg.Any<CancellationToken>()).Returns([potato, tomato]);

        var catalog = await _service.GetCatalogAsync(TestContext.Current.CancellationToken);

        var products = catalog[0].Products;
        Assert.Null(products.Single(p => p.NameEn == "Potato").ImageUrl);
        Assert.Equal("http://localhost:5080/uploads/products/tomato.jpg", products.Single(p => p.NameEn == "Tomato").ImageUrl);
    }

    [Fact]
    public async Task Groups_active_products_under_their_category_in_category_order()
    {
        var vegetables = new Category("সবজি", "Vegetables", sortOrder: 1);
        var fruit = new Category("ফল", "Fruit", sortOrder: 2);
        var tomato = new Product("টমেটো", "Tomato", vegetables.Id, ProductUnit.Kg);
        var mango = new Product("আম", "Mango", fruit.Id, ProductUnit.Kg);

        _categoryRepository.ListAsync(Arg.Any<CancellationToken>()).Returns([vegetables, fruit]);
        _productRepository.ListAsync(null, false, Arg.Any<CancellationToken>()).Returns([mango, tomato]);

        var catalog = await _service.GetCatalogAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["Vegetables", "Fruit"], catalog.Select(c => c.NameEn));
        Assert.Equal("Tomato", Assert.Single(catalog[0].Products).NameEn);
        Assert.Equal("Mango", Assert.Single(catalog[1].Products).NameEn);
    }

    [Fact]
    public async Task Leaves_out_categories_without_active_products()
    {
        var vegetables = new Category("সবজি", "Vegetables", sortOrder: 1);
        var empty = new Category("মাছ", "Fish", sortOrder: 2);
        var tomato = new Product("টমেটো", "Tomato", vegetables.Id, ProductUnit.Kg);

        _categoryRepository.ListAsync(Arg.Any<CancellationToken>()).Returns([vegetables, empty]);
        _productRepository.ListAsync(null, false, Arg.Any<CancellationToken>()).Returns([tomato]);

        var catalog = await _service.GetCatalogAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Vegetables", Assert.Single(catalog).NameEn);
    }

    [Fact]
    public async Task Asks_the_repository_for_active_products_only()
    {
        _categoryRepository.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        _productRepository.ListAsync(Arg.Any<Guid?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns([]);

        await _service.GetCatalogAsync(TestContext.Current.CancellationToken);

        await _productRepository.Received(1).ListAsync(null, false, Arg.Any<CancellationToken>());
    }
}