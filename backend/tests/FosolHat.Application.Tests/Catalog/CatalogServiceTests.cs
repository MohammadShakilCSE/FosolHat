using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Catalog.Services;
using FosolHat.Domain.Catalog;
using NSubstitute;
using Xunit;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Tests.Catalog;

public class CatalogServiceTests
{
    private readonly ICategoryRepository _categoryRepository = Substitute.For<ICategoryRepository>();
    private readonly IProductRepository _productRepository = Substitute.For<IProductRepository>();
    private readonly IPriceListRepository _priceListRepository = Substitute.For<IPriceListRepository>();
    private readonly IProductImageStorage _imageStorage = Substitute.For<IProductImageStorage>();
    private readonly CatalogService _service;

    public CatalogServiceTests()
    {
        _service = new CatalogService(_categoryRepository, _productRepository, _priceListRepository, _imageStorage);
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

        var catalog = await _service.GetCatalogAsync(cycleId: null, Market.Dhaka, TestContext.Current.CancellationToken);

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

        var catalog = await _service.GetCatalogAsync(cycleId: null, Market.Dhaka, TestContext.Current.CancellationToken);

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

        var catalog = await _service.GetCatalogAsync(cycleId: null, Market.Dhaka, TestContext.Current.CancellationToken);

        Assert.Equal("Vegetables", Assert.Single(catalog).NameEn);
    }

    [Fact]
    public async Task Asks_the_repository_for_active_products_only()
    {
        _categoryRepository.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        _productRepository.ListAsync(Arg.Any<Guid?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns([]);

        await _service.GetCatalogAsync(cycleId: null, Market.Dhaka, TestContext.Current.CancellationToken);

        await _productRepository.Received(1).ListAsync(null, false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Without_a_cycle_products_have_no_price()
    {
        var vegetables = new Category("সবজি", "Vegetables", sortOrder: 1);
        var tomato = new Product("টমেটো", "Tomato", vegetables.Id, ProductUnit.Kg);
        _categoryRepository.ListAsync(Arg.Any<CancellationToken>()).Returns([vegetables]);
        _productRepository.ListAsync(null, false, Arg.Any<CancellationToken>()).Returns([tomato]);

        var catalog = await _service.GetCatalogAsync(cycleId: null, Market.Dhaka, TestContext.Current.CancellationToken);

        Assert.Null(Assert.Single(catalog[0].Products).BuyerPrice);
    }

    [Fact]
    public async Task With_a_cycle_shows_only_products_on_the_published_price_list_with_their_buyer_price()
    {
        var vegetables = new Category("সবজি", "Vegetables", sortOrder: 1);
        var fruit = new Category("ফল", "Fruit", sortOrder: 2);
        var tomato = new Product("টমেটো", "Tomato", vegetables.Id, ProductUnit.Kg);
        var potato = new Product("আলু", "Potato", vegetables.Id, ProductUnit.Kg);
        var mango = new Product("আম", "Mango", fruit.Id, ProductUnit.Kg);
        var cycleId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var priceList = new PriceList(cycleId, Market.Dhaka, now);
        priceList.SetItem(tomato.Id, 40, 60, 10, now);
        priceList.Publish(now);

        _priceListRepository.GetPublishedAsync(cycleId, Market.Dhaka, Arg.Any<CancellationToken>()).Returns(priceList);
        _categoryRepository.ListAsync(Arg.Any<CancellationToken>()).Returns([vegetables, fruit]);
        _productRepository.ListAsync(null, false, Arg.Any<CancellationToken>()).Returns([mango, potato, tomato]);

        var catalog = await _service.GetCatalogAsync(cycleId, Market.Dhaka, TestContext.Current.CancellationToken);

        // Fruit disappears: none of its products has a price this week.
        var category = Assert.Single(catalog);
        var product = Assert.Single(category.Products);
        Assert.Equal("Tomato", product.NameEn);
        Assert.Equal(60, product.BuyerPrice);
    }

    [Fact]
    public async Task With_a_cycle_without_a_published_price_list_the_catalogue_is_empty()
    {
        var catalog = await _service.GetCatalogAsync(Guid.NewGuid(), Market.Dhaka, TestContext.Current.CancellationToken);

        Assert.Empty(catalog);
        await _productRepository.DidNotReceive().ListAsync(Arg.Any<Guid?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }
}
