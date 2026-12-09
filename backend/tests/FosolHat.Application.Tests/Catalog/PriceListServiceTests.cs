using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Catalog.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Catalog;
using FosolHat.Domain.Common;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Catalog;

public class PriceListServiceTests
{
    private readonly IPriceListRepository _priceListRepository = Substitute.For<IPriceListRepository>();
    private readonly IProductRepository _productRepository = Substitute.For<IProductRepository>();
    private readonly ICycleLookup _cycleLookup = Substitute.For<ICycleLookup>();
    private readonly ICatalogUnitOfWork _unitOfWork = Substitute.For<ICatalogUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly PriceListService _service;

    private readonly Product _tomato = new("টমেটো", "Tomato", Guid.NewGuid(), ProductUnit.Kg);
    private readonly Product _potato = new("আলু", "Potato", Guid.NewGuid(), ProductUnit.Kg);
    private readonly CycleInfo _openCycle;

    public PriceListServiceTests()
    {
        // The clock is 1 Dec 08:00 UTC; this cycle's cut-off is a day later.
        _openCycle = new CycleInfo(Guid.NewGuid(), "Main", new DateOnly(2026, 11, 28), _timeProvider.Now.AddDays(1), IsOpen: true);
        _cycleLookup.GetAsync(_openCycle.Id, Arg.Any<CancellationToken>()).Returns(_openCycle);

        _productRepository.GetByIdAsync(_tomato.Id, Arg.Any<CancellationToken>()).Returns(_tomato);
        _productRepository.GetByIdAsync(_potato.Id, Arg.Any<CancellationToken>()).Returns(_potato);
        _productRepository.ListAsync(null, true, Arg.Any<CancellationToken>()).Returns([_potato, _tomato]);
        _productRepository.ListAsync(null, false, Arg.Any<CancellationToken>())
            .Returns(_ => [.. new[] { _potato, _tomato }.Where(p => p.IsActive)]);

        _service = new PriceListService(
            _priceListRepository, _productRepository, _cycleLookup, _unitOfWork, _timeProvider, NullLogger<PriceListService>.Instance);
    }

    private PriceList DraftFor(CycleInfo cycle)
    {
        var priceList = new PriceList(cycle.Id, Market.Dhaka, _timeProvider.Now);
        _priceListRepository.GetByIdAsync(priceList.Id, Arg.Any<CancellationToken>()).Returns(priceList);
        return priceList;
    }

    [Fact]
    public async Task Create_saves_an_empty_draft()
    {
        var result = await _service.CreateAsync(
            new CreatePriceListRequest(_openCycle.Id, Market.Dhaka, CopyFromPriceListId: null), CancellationToken.None);

        Assert.Equal(PriceListStatus.Draft, result.Status);
        Assert.Empty(result.Items);
        _priceListRepository.Received(1).Add(Arg.Is<PriceList>(p => p.CycleId == _openCycle.Id && p.Market == Market.Dhaka));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_for_a_missing_cycle_returns_cycle_not_found()
    {
        var error = await Assert.ThrowsAsync<NotFoundException>(() => _service.CreateAsync(
            new CreatePriceListRequest(Guid.NewGuid(), Market.Dhaka, null), CancellationToken.None));

        Assert.Equal("cycle.not_found", error.Code);
    }

    [Fact]
    public async Task Create_after_the_cutoff_is_not_allowed()
    {
        _timeProvider.Now = _openCycle.CutoffAt;

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.CreateAsync(
            new CreatePriceListRequest(_openCycle.Id, Market.Dhaka, null), CancellationToken.None));

        Assert.Equal("price_list.cycle_closed", error.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_for_a_locked_cycle_is_not_allowed()
    {
        var lockedCycle = _openCycle with { Id = Guid.NewGuid(), IsOpen = false };
        _cycleLookup.GetAsync(lockedCycle.Id, Arg.Any<CancellationToken>()).Returns(lockedCycle);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.CreateAsync(
            new CreatePriceListRequest(lockedCycle.Id, Market.Dhaka, null), CancellationToken.None));

        Assert.Equal("price_list.cycle_closed", error.Code);
    }

    [Fact]
    public async Task Create_a_second_list_for_the_same_cycle_and_market_returns_already_exists()
    {
        _priceListRepository.ExistsAsync(_openCycle.Id, Market.Dhaka, Arg.Any<CancellationToken>()).Returns(true);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.CreateAsync(
            new CreatePriceListRequest(_openCycle.Id, Market.Dhaka, null), CancellationToken.None));

        Assert.Equal("price_list.already_exists", error.Code);
        _priceListRepository.DidNotReceive().Add(Arg.Any<PriceList>());
    }

    [Fact]
    public async Task Create_with_a_copy_source_copies_the_prices_of_active_products_only()
    {
        var lastWeek = new PriceList(Guid.NewGuid(), Market.Dhaka, _timeProvider.Now.AddDays(-7));
        lastWeek.SetItem(_tomato.Id, 40, 60, 10, _timeProvider.Now.AddDays(-7));
        lastWeek.SetItem(_potato.Id, 20, 30, 0, _timeProvider.Now.AddDays(-7));
        lastWeek.Publish(_timeProvider.Now.AddDays(-7));
        _priceListRepository.GetByIdAsync(lastWeek.Id, Arg.Any<CancellationToken>()).Returns(lastWeek);
        _potato.Deactivate();

        var result = await _service.CreateAsync(
            new CreatePriceListRequest(_openCycle.Id, Market.Dhaka, lastWeek.Id), CancellationToken.None);

        var item = Assert.Single(result.Items);
        Assert.Equal("Tomato", item.ProductNameEn);
        Assert.Equal(40, item.FarmerPrice);
        Assert.Equal(60, item.BuyerPrice);
        Assert.Equal(PriceListStatus.Draft, result.Status);
    }

    [Fact]
    public async Task Create_with_a_missing_copy_source_returns_price_list_not_found()
    {
        var error = await Assert.ThrowsAsync<NotFoundException>(() => _service.CreateAsync(
            new CreatePriceListRequest(_openCycle.Id, Market.Dhaka, Guid.NewGuid()), CancellationToken.None));

        Assert.Equal("price_list.not_found", error.Code);
    }

    [Fact]
    public async Task SetItem_saves_the_price_and_returns_the_list_with_product_names()
    {
        var priceList = DraftFor(_openCycle);

        var result = await _service.SetItemAsync(
            priceList.Id, _tomato.Id, new SetPriceItemRequest(40, 60, 10), CancellationToken.None);

        var item = Assert.Single(result.Items);
        Assert.Equal("Tomato", item.ProductNameEn);
        Assert.Equal(ProductUnit.Kg, item.Unit);
        Assert.Equal(60, item.BuyerPrice);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetItem_of_a_missing_price_list_returns_not_found()
    {
        var error = await Assert.ThrowsAsync<NotFoundException>(() => _service.SetItemAsync(
            Guid.NewGuid(), _tomato.Id, new SetPriceItemRequest(40, 60, 10), CancellationToken.None));

        Assert.Equal("price_list.not_found", error.Code);
    }

    [Fact]
    public async Task SetItem_of_a_missing_product_returns_product_not_found()
    {
        var priceList = DraftFor(_openCycle);

        var error = await Assert.ThrowsAsync<NotFoundException>(() => _service.SetItemAsync(
            priceList.Id, Guid.NewGuid(), new SetPriceItemRequest(40, 60, 10), CancellationToken.None));

        Assert.Equal("product.not_found", error.Code);
    }

    [Fact]
    public async Task SetItem_of_an_inactive_product_is_not_allowed()
    {
        var priceList = DraftFor(_openCycle);
        _potato.Deactivate();

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.SetItemAsync(
            priceList.Id, _potato.Id, new SetPriceItemRequest(20, 30, 0), CancellationToken.None));

        Assert.Equal("price_list.product_inactive", error.Code);
        Assert.Empty(priceList.Items);
    }

    [Fact]
    public async Task SetItem_after_the_cutoff_is_not_allowed()
    {
        var priceList = DraftFor(_openCycle);
        _timeProvider.Now = _openCycle.CutoffAt.AddMinutes(1);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.SetItemAsync(
            priceList.Id, _tomato.Id, new SetPriceItemRequest(40, 60, 10), CancellationToken.None));

        Assert.Equal("price_list.cycle_closed", error.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveItem_saves_the_list_without_the_product()
    {
        var priceList = DraftFor(_openCycle);
        priceList.SetItem(_tomato.Id, 40, 60, 10, _timeProvider.Now);

        var result = await _service.RemoveItemAsync(priceList.Id, _tomato.Id, CancellationToken.None);

        Assert.Empty(result.Items);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Publish_saves_the_published_list()
    {
        var priceList = DraftFor(_openCycle);
        priceList.SetItem(_tomato.Id, 40, 60, 10, _timeProvider.Now);

        var result = await _service.PublishAsync(priceList.Id, CancellationToken.None);

        Assert.Equal(PriceListStatus.Published, result.Status);
        Assert.Equal(_timeProvider.Now, result.PublishedAt);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Publish_of_an_empty_list_is_not_saved()
    {
        var priceList = DraftFor(_openCycle);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.PublishAsync(priceList.Id, CancellationToken.None));

        Assert.Equal("price_list.empty", error.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
