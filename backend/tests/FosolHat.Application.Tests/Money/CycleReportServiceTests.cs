using FosolHat.Application.Common;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Application.Money.Services;
using FosolHat.Domain.Money;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Money;

public class CycleReportServiceTests
{
    private readonly ICycleLookup _cycleLookup = Substitute.For<ICycleLookup>();
    private readonly IOrderLookup _orderLookup = Substitute.For<IOrderLookup>();
    private readonly IDeliveryLookup _deliveryLookup = Substitute.For<IDeliveryLookup>();
    private readonly IFarmerEarningsLookup _farmerEarningsLookup = Substitute.For<IFarmerEarningsLookup>();
    private readonly IPayoutBatchRepository _payoutBatchRepository = Substitute.For<IPayoutBatchRepository>();
    private readonly ILedgerRepository _ledgerRepository = Substitute.For<ILedgerRepository>();
    private readonly CycleReportService _service;

    private readonly CycleInfo _cycle = new(Guid.NewGuid(), "Main", new DateOnly(2026, 12, 5), DateTimeOffset.UtcNow, false);
    private readonly Guid _tomato = Guid.NewGuid();
    private readonly Guid _potato = Guid.NewGuid();
    private readonly Guid _eggs = Guid.NewGuid();

    public CycleReportServiceTests()
    {
        _cycleLookup.GetAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns(_cycle);
        _orderLookup.GetDemandAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns([]);
        _deliveryLookup.ListDeliveredForCycleAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns([]);
        _farmerEarningsLookup.ListPurchasesByProductAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns([]);
        _ledgerRepository.ListExistingReferencesAsync(JournalType.DeliveryCharge, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _service = new CycleReportService(
            _cycleLookup, _orderLookup, _deliveryLookup, _farmerEarningsLookup, _payoutBatchRepository, _ledgerRepository);
    }

    [Fact]
    public async Task Unknown_cycle_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.GetAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("cycle.not_found", exception.Code);
    }

    [Fact]
    public async Task Sales_purchases_and_margin_are_added_up_per_product_and_in_total()
    {
        _orderLookup.GetDemandAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns([
            new ProductDemandInfo(_tomato, "টমেটো", "Tomato", "Kg", 12),
            new ProductDemandInfo(_eggs, "ডিম", "Eggs", "Dozen", 3),
        ]);
        var charged = new DeliveredOrderDetailsInfo(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, [
            new DeliveredLineInfo(_tomato, "টমেটো", "Tomato", "Kg", 10, 60),
            new DeliveredLineInfo(_potato, "আলু", "Potato", "Kg", 5, 36),
        ]);
        var notChargedYet = new DeliveredOrderDetailsInfo(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, [
            new DeliveredLineInfo(_tomato, "টমেটো", "Tomato", "Kg", 1.5m, 60),
        ]);
        _deliveryLookup.ListDeliveredForCycleAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns([charged, notChargedYet]);
        _ledgerRepository.ListExistingReferencesAsync(JournalType.DeliveryCharge, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([charged.DeliveryId]);
        _farmerEarningsLookup.ListPurchasesByProductAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns([
            new ProductPurchaseInfo(_tomato, "টমেটো", "Tomato", "Kg", 10, 3, 1, 400),
        ]);

        var report = await _service.GetAsync(_cycle.Id, CancellationToken.None);

        // Tomato: 11.5 kg × 60 = 690 sold, 400 paid to farmers.
        var tomato = report.Products.Single(p => p.ProductId == _tomato);
        Assert.Equal(12, tomato.OrderedQuantity);
        Assert.Equal(11.5m, tomato.DeliveredQuantity);
        Assert.Equal(690, tomato.Sales);
        Assert.Equal(13, tomato.BoughtQuantity);
        Assert.Equal(1, tomato.RejectedQuantity);
        Assert.Equal(290, tomato.GrossMargin);

        // Eggs were ordered but not delivered or bought; potatoes were delivered but not bought this cycle.
        Assert.Equal(0, report.Products.Single(p => p.ProductId == _eggs).Sales);
        Assert.Equal(180, report.Products.Single(p => p.ProductId == _potato).GrossMargin);
        Assert.Equal(["Tomato", "Potato", "Eggs"], report.Products.Select(p => p.NameEn));

        Assert.Equal(2, report.Summary.DeliveriesDelivered);
        Assert.Equal(870, report.Summary.Sales);
        Assert.Equal(780, report.Summary.SalesCharged);
        Assert.Equal(400, report.Summary.FarmerPurchases);
        Assert.Equal(470, report.Summary.GrossMargin);
        Assert.Equal(54.0m, report.Summary.GrossMarginPercent);
        Assert.Null(report.Summary.PayoutStatus);
        Assert.Equal(0, report.Summary.FarmerPayoutsPaid);
    }

    [Fact]
    public async Task A_paid_batch_shows_what_was_paid_out()
    {
        var batch = new PayoutBatch(_cycle.Id, [new PayoutFarmer(Guid.NewGuid(), "Rahim", "+8801811111111", null, "Dhamrai", 400)], Guid.NewGuid(), DateTimeOffset.UtcNow);
        batch.MarkPaid("Main", Guid.NewGuid(), DateTimeOffset.UtcNow);
        _payoutBatchRepository.FindForCycleAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns(batch);

        var report = await _service.GetAsync(_cycle.Id, CancellationToken.None);

        Assert.Equal(PayoutBatchStatus.Paid, report.Summary.PayoutStatus);
        Assert.Equal(400, report.Summary.FarmerPayoutsPaid);
        Assert.Null(report.Summary.GrossMarginPercent);
    }
}
