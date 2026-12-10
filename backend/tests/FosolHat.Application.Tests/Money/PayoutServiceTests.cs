using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Application.Money.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Money;

public class PayoutServiceTests
{
    private readonly IPayoutBatchRepository _batchRepository = Substitute.For<IPayoutBatchRepository>();
    private readonly ILedgerRepository _ledgerRepository = Substitute.For<ILedgerRepository>();
    private readonly IFarmerEarningsLookup _earningsLookup = Substitute.For<IFarmerEarningsLookup>();
    private readonly ICycleLookup _cycleLookup = Substitute.For<ICycleLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMoneyUnitOfWork _unitOfWork = Substitute.For<IMoneyUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly PayoutService _service;

    private readonly CycleInfo _cycle;
    private readonly FarmerEarningInfo _karim = new(Guid.NewGuid(), "Karim", "+8801711111111", "+8801799999999", "Savar hub", 4080);
    private readonly FarmerEarningInfo _rahima = new(Guid.NewGuid(), "Rahima", "+8801722222222", null, "Savar hub", 1250.5m);

    public PayoutServiceTests()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());
        _cycle = new CycleInfo(Guid.NewGuid(), "Main", new DateOnly(2026, 12, 5), _timeProvider.Now, IsOpen: false);
        _cycleLookup.GetAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns(_cycle);
        _earningsLookup.ListForCycleAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns([_karim, _rahima]);

        _service = new PayoutService(
            _batchRepository, _ledgerRepository, _earningsLookup, _cycleLookup, _currentUser, _unitOfWork, _timeProvider);
    }

    private PayoutBatch ExistingBatch()
    {
        var farmers = new List<PayoutFarmer>
        {
            new(_karim.FarmerId, "Karim", _karim.PhoneNumber, _karim.BkashNumber, "Savar hub", 4080),
            new(_rahima.FarmerId, "Rahima", _rahima.PhoneNumber, null, "Savar hub", 1250.5m),
        };
        var batch = new PayoutBatch(_cycle.Id, farmers, Guid.NewGuid(), _timeProvider.Now);
        _batchRepository.GetByIdAsync(batch.Id, Arg.Any<CancellationToken>()).Returns(batch);
        return batch;
    }

    [Fact]
    public async Task Create_builds_the_batch_from_the_harvest()
    {
        var result = await _service.CreateAsync(new CreatePayoutBatchRequest(_cycle.Id), CancellationToken.None);

        Assert.Equal(5330.5m, result.Total);
        Assert.Equal("Main · 5 Dec 2026", result.CycleName);
        Assert.Equal(["Karim", "Rahima"], result.Payouts.Select(p => p.FarmerName));
        _batchRepository.Received(1).Add(Arg.Any<PayoutBatch>());
    }

    [Fact]
    public async Task Create_refuses_a_second_batch_for_the_week()
    {
        _batchRepository.ExistsForCycleAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns(true);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.CreateAsync(new CreatePayoutBatchRequest(_cycle.Id), CancellationToken.None));
        Assert.Equal("payout_batch.already_exists", exception.Code);
    }

    [Fact]
    public async Task MarkPaid_records_one_ledger_journal_per_farmer()
    {
        var batch = ExistingBatch();

        var result = await _service.MarkPaidAsync(batch.Id, CancellationToken.None);

        Assert.Equal(PayoutBatchStatus.Paid, result.Status);
        _ledgerRepository.Received(2).Add(Arg.Is<Journal>(j => j.Type == JournalType.FarmerPayout));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_paid_batch_cannot_be_deleted()
    {
        var batch = ExistingBatch();
        batch.MarkPaid("Main", Guid.NewGuid(), _timeProvider.Now);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.DeleteAsync(batch.Id, CancellationToken.None));
        Assert.Equal("payout_batch.already_paid", exception.Code);
    }

    [Fact]
    public async Task The_csv_lists_only_bkash_farmers_in_local_number_form()
    {
        var batch = ExistingBatch();

        var csv = await _service.BuildBkashCsvAsync(batch.Id, CancellationToken.None);

        var lines = csv.Trim().Split(Environment.NewLine);
        Assert.Equal("Wallet,Amount,Reference", lines[0]);
        Assert.Equal(2, lines.Length);
        Assert.StartsWith("01799999999,4080.00,FosolHat ", lines[1]);
    }
}
