using FosolHat.Application.Money.Interfaces;
using FosolHat.Application.Money.Services;
using FosolHat.Domain.Money;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Money;

public class InvoiceJobServiceTests
{
    private readonly IInvoiceRepository _invoiceRepository = Substitute.For<IInvoiceRepository>();
    private readonly ICreditTermsRepository _creditTermsRepository = Substitute.For<ICreditTermsRepository>();
    private readonly ILedgerRepository _ledgerRepository = Substitute.For<ILedgerRepository>();
    private readonly IMoneyUnitOfWork _unitOfWork = Substitute.For<IMoneyUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new() { Now = new DateTimeOffset(2026, 12, 16, 4, 0, 0, TimeSpan.Zero) };
    private readonly InvoiceJobService _service;
    private readonly CreditTerms _spiceGarden;

    public InvoiceJobServiceTests()
    {
        _spiceGarden = new CreditTerms(Guid.NewGuid());
        _spiceGarden.Change(PaymentTerms.Credit, 20000, 7, Guid.NewGuid(), _timeProvider.Now);
        _creditTermsRepository.ListOnCreditAsync(Arg.Any<CancellationToken>()).Returns([_spiceGarden]);

        _service = new InvoiceJobService(
            _invoiceRepository, _creditTermsRepository, _ledgerRepository, _unitOfWork, _timeProvider, NullLogger<InvoiceJobService>.Instance);
    }

    [Theory]
    [InlineData("2026-12-14", "2026-12-07")] // Monday: the week that just ended
    [InlineData("2026-12-16", "2026-12-07")] // Wednesday
    [InlineData("2026-12-20", "2026-12-07")] // Sunday: this week isn't over yet
    public void Last_weeks_monday(string today, string expected)
    {
        Assert.Equal(DateOnly.Parse(expected), InvoiceJobService.LastWeeksMonday(DateOnly.Parse(today)));
    }

    [Fact]
    public async Task Issues_last_weeks_invoice_from_the_ledger()
    {
        var delivery = Journal.DeliveryCharge(_spiceGarden.OrganizationId, Guid.NewGuid(), 930, "Delivery on 9 Dec 2026",
            new DateTimeOffset(2026, 12, 9, 3, 0, 0, TimeSpan.Zero));
        _ledgerRepository.GetBalanceBeforeAsync(LedgerAccount.BuyerWallet, _spiceGarden.OrganizationId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(-100);
        _ledgerRepository.ListJournalsBetweenAsync(
                LedgerAccount.BuyerWallet, _spiceGarden.OrganizationId,
                new DateTimeOffset(2026, 12, 6, 18, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 13, 18, 0, 0, TimeSpan.Zero),
                Arg.Any<CancellationToken>())
            .Returns([delivery]);
        Invoice? added = null;
        _invoiceRepository.Add(Arg.Do<Invoice>(invoice => added = invoice));

        var result = await _service.IssueWeeklyInvoicesAsync(CancellationToken.None);

        Assert.Equal(1, result.Issued);
        Assert.NotNull(added);
        Assert.Equal(new DateOnly(2026, 12, 7), added.PeriodStart);
        Assert.Equal(1030, added.AmountDue);
        Assert.Equal(-930, Assert.Single(added.Lines).Amount);
        Assert.Equal(new DateOnly(2026, 12, 23), added.DueDate);
    }

    [Fact]
    public async Task Does_not_issue_twice()
    {
        _invoiceRepository.ExistsAsync(_spiceGarden.OrganizationId, new DateOnly(2026, 12, 7), Arg.Any<CancellationToken>()).Returns(true);

        var result = await _service.IssueWeeklyInvoicesAsync(CancellationToken.None);

        Assert.Equal(0, result.Issued);
        _invoiceRepository.DidNotReceive().Add(Arg.Any<Invoice>());
    }

    [Fact]
    public async Task A_quiet_week_with_nothing_owed_gets_no_invoice()
    {
        _ledgerRepository.ListJournalsBetweenAsync(Arg.Any<LedgerAccount>(), Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _ledgerRepository.GetBalanceBeforeAsync(Arg.Any<LedgerAccount>(), Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(50);

        var result = await _service.IssueWeeklyInvoicesAsync(CancellationToken.None);

        Assert.Equal(0, result.Issued);
    }

    [Fact]
    public async Task Marks_an_invoice_paid_when_payments_since_the_week_cover_it()
    {
        var invoice = new Invoice(_spiceGarden.OrganizationId, new DateOnly(2026, 11, 30), -500, [], 7, _timeProvider.Now.AddDays(-9));
        _invoiceRepository.ListOpenAsync(Arg.Any<CancellationToken>()).Returns([invoice]);
        // The week ended Monday 7 Dec 00:00 in Dhaka = 6 Dec 18:00 UTC.
        _ledgerRepository.GetMoneyInSinceAsync(
                LedgerAccount.BuyerWallet, _spiceGarden.OrganizationId, new DateTimeOffset(2026, 12, 6, 18, 0, 0, TimeSpan.Zero), Arg.Any<CancellationToken>())
            .Returns(500);

        var paid = await _service.MarkPaidInvoicesAsync(CancellationToken.None);

        Assert.Equal(1, paid);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
    }
}
