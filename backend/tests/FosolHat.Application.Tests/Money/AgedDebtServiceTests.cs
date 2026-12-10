using FosolHat.Application.Common;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Application.Money.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Money;

public class DebtAgingTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);

    [Fact]
    public void Payments_clear_the_oldest_charges_so_the_newest_are_what_is_owed()
    {
        // Charged 300 three days ago, 500 twenty days ago and 400 fifty days ago; 600 is still owed.
        var charges = new List<DatedCharge>
        {
            new(Today.AddDays(-3), 300),
            new(Today.AddDays(-20), 500),
            new(Today.AddDays(-50), 400),
        };

        var aged = DebtAging.Age(600, charges, Today);

        Assert.Equal(300, aged.Days0To7);
        Assert.Equal(300, aged.Days8To30);
        Assert.Equal(0, aged.Days31To60);
        Assert.Equal(0, aged.Over60Days);
        Assert.Equal(600, aged.Total);
    }

    [Fact]
    public void The_bucket_edges_are_7_30_and_60_days()
    {
        var charges = new List<DatedCharge>
        {
            new(Today.AddDays(-7), 1),
            new(Today.AddDays(-8), 10),
            new(Today.AddDays(-30), 100),
            new(Today.AddDays(-31), 1000),
            new(Today.AddDays(-60), 10000),
            new(Today.AddDays(-61), 100000),
        };

        var aged = DebtAging.Age(111111, charges, Today);

        Assert.Equal(1, aged.Days0To7);
        Assert.Equal(110, aged.Days8To30);
        Assert.Equal(11000, aged.Days31To60);
        Assert.Equal(100000, aged.Over60Days);
    }

    [Fact]
    public void Debt_older_than_the_history_counts_as_over_60_days()
    {
        var charges = new List<DatedCharge> { new(Today.AddDays(-1), 100) };

        var aged = DebtAging.Age(250, charges, Today);

        Assert.Equal(100, aged.Days0To7);
        Assert.Equal(150, aged.Over60Days);
    }
}

public class AgedDebtServiceTests
{
    private readonly ILedgerRepository _ledgerRepository = Substitute.For<ILedgerRepository>();
    private readonly ICreditTermsRepository _creditTermsRepository = Substitute.For<ICreditTermsRepository>();
    private readonly IInvoiceRepository _invoiceRepository = Substitute.For<IInvoiceRepository>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly AgedDebtService _service;

    private readonly OrganizationInfo _spiceGarden = new(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5", "Dhanmondi", DeliverySlot.Morning);
    private readonly OrganizationInfo _greenShop = new(Guid.NewGuid(), "Green Shop", Market.Dhaka, "+8801722222222", "Shop 3", "Banani", DeliverySlot.Morning);

    public AgedDebtServiceTests()
    {
        _organizationLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([_spiceGarden, _greenShop]);
        _creditTermsRepository.ListOnCreditAsync(Arg.Any<CancellationToken>()).Returns([]);
        _invoiceRepository.ListOpenAsync(Arg.Any<CancellationToken>()).Returns([]);
        _ledgerRepository.ListJournalsAsync(Arg.Any<LedgerAccount>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _service = new AgedDebtService(_ledgerRepository, _creditTermsRepository, _invoiceRepository, _organizationLookup, _timeProvider);
    }

    [Fact]
    public async Task Only_buyers_below_zero_are_listed_largest_debt_first_with_ages_from_their_charges()
    {
        var now = _timeProvider.Now;
        _ledgerRepository.ListBalancesAsync(LedgerAccount.BuyerWallet, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, decimal> { [_spiceGarden.Id] = -500, [_greenShop.Id] = -1500, [Guid.NewGuid()] = 200 });
        _ledgerRepository.ListJournalsAsync(LedgerAccount.BuyerWallet, _greenShop.Id, Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns([
                Journal.DeliveryCharge(_greenShop.Id, Guid.NewGuid(), 1000, "Delivery", now.AddDays(-2)),
                Journal.TopUp(_greenShop.Id, 300, TopUpMethod.Cash, null, Guid.NewGuid(), now.AddDays(-10)),
                Journal.DeliveryCharge(_greenShop.Id, Guid.NewGuid(), 800, "Delivery", now.AddDays(-40)),
            ]);

        var report = await _service.GetReportAsync(CancellationToken.None);

        Assert.Equal(["Green Shop", "Spice Garden"], report.Buyers.Select(b => b.OrganizationName));
        var green = report.Buyers[0];
        Assert.Equal(1000, green.Amounts.Days0To7);
        // The top-up is not a charge; the rest of the debt comes from the charge 40 days ago.
        Assert.Equal(500, green.Amounts.Days31To60);
        Assert.Equal(1500, green.Amounts.Total);
        Assert.Equal(PaymentTerms.Prepaid, green.Terms);
        Assert.Equal(2000, report.Totals.Total);
    }

    [Fact]
    public async Task A_credit_buyer_shows_their_limit_and_oldest_overdue_invoice()
    {
        _ledgerRepository.ListBalancesAsync(LedgerAccount.BuyerWallet, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, decimal> { [_spiceGarden.Id] = -900 });
        var terms = new CreditTerms(_spiceGarden.Id);
        terms.Change(PaymentTerms.Credit, 5000, 7, Guid.NewGuid(), _timeProvider.Now);
        _creditTermsRepository.ListOnCreditAsync(Arg.Any<CancellationToken>()).Returns([terms]);

        var report = await _service.GetReportAsync(CancellationToken.None);

        var row = Assert.Single(report.Buyers);
        Assert.Equal(PaymentTerms.Credit, row.Terms);
        Assert.Equal(5000, row.CreditLimit);
        Assert.Equal("+8801711111111", row.ContactPhone);
        Assert.Equal(0, row.OpenInvoices);
        Assert.False(row.IsOverdue);
    }
}
