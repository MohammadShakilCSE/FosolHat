using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using Xunit;

namespace FosolHat.Domain.Tests.Money;

public class PayoutBatchTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private readonly Guid _userId = Guid.NewGuid();
    private readonly PayoutFarmer _karim = new(Guid.NewGuid(), "Karim", "+8801711111111", "+8801711111111", "Savar hub", 4080);
    private readonly PayoutFarmer _rahima = new(Guid.NewGuid(), "Rahima", "+8801722222222", null, "Savar hub", 1250.5m);
    private readonly PayoutFarmer _nothing = new(Guid.NewGuid(), "Jamal", "+8801733333333", null, "Savar hub", 0);

    [Fact]
    public void A_batch_pays_every_farmer_who_earned_something()
    {
        var batch = new PayoutBatch(Guid.NewGuid(), [_karim, _rahima, _nothing], _userId, Now);

        Assert.Equal(PayoutBatchStatus.Draft, batch.Status);
        Assert.Equal(2, batch.Payouts.Count);
        Assert.Equal(5330.5m, batch.Total);
    }

    [Fact]
    public void A_batch_with_nothing_to_pay_is_refused()
    {
        var exception = Assert.Throws<BusinessRuleException>(() => new PayoutBatch(Guid.NewGuid(), [_nothing], _userId, Now));
        Assert.Equal("payout_batch.nothing_to_pay", exception.Code);
    }

    [Fact]
    public void Marking_paid_returns_one_journal_per_payout_and_is_final()
    {
        var batch = new PayoutBatch(Guid.NewGuid(), [_karim, _rahima], _userId, Now);

        var journals = batch.MarkPaid("Main · 5 Dec 2026", _userId, Now);

        Assert.Equal(PayoutBatchStatus.Paid, batch.Status);
        Assert.Equal(Now, batch.PaidAt);
        Assert.Equal(2, journals.Count);
        Assert.All(journals, j => Assert.Equal(JournalType.FarmerPayout, j.Type));
        Assert.Contains(journals, j => j.Entries.Any(e => e.Account == LedgerAccount.FarmerPurchases && e.OwnerId == _karim.FarmerId && e.Amount == 4080));

        var exception = Assert.Throws<BusinessRuleException>(() => batch.MarkPaid("Main", _userId, Now));
        Assert.Equal("payout_batch.already_paid", exception.Code);
    }
}
