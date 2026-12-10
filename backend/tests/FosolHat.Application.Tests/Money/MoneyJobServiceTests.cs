using FosolHat.Application.Common;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Application.Money.Services;
using FosolHat.Domain.Money;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Money;

public class MoneyJobServiceTests
{
    private readonly ILedgerRepository _ledgerRepository = Substitute.For<ILedgerRepository>();
    private readonly IDeliveryLookup _deliveryLookup = Substitute.For<IDeliveryLookup>();
    private readonly IComplaintLookup _complaintLookup = Substitute.For<IComplaintLookup>();
    private readonly IMoneyUnitOfWork _unitOfWork = Substitute.For<IMoneyUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly MoneyJobService _service;

    public MoneyJobServiceTests()
    {
        _service = new MoneyJobService(_ledgerRepository, _deliveryLookup, _complaintLookup, _unitOfWork, _timeProvider, NullLogger<MoneyJobService>.Instance);
    }

    private DeliveredOrderInfo Delivered(decimal total)
    {
        return new DeliveredOrderInfo(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), total, _timeProvider.Now.AddHours(-2));
    }

    [Fact]
    public async Task Charges_only_deliveries_not_charged_yet_and_with_something_to_pay()
    {
        var newDelivery = Delivered(930);
        var chargedBefore = Delivered(500);
        var allRefused = Delivered(0);
        _deliveryLookup.ListDeliveredAsync(_timeProvider.Now.AddDays(-30), Arg.Any<CancellationToken>())
            .Returns([newDelivery, chargedBefore, allRefused]);
        _ledgerRepository.ListExistingReferencesAsync(JournalType.DeliveryCharge, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([chargedBefore.DeliveryId]);

        var charged = await _service.ChargeDeliveredOrdersAsync(CancellationToken.None);

        Assert.Equal(1, charged);
        _ledgerRepository.Received(1).Add(Arg.Is<Journal>(j =>
            j.Type == JournalType.DeliveryCharge && j.ReferenceId == newDelivery.DeliveryId && j.Description == "Delivery on 1 Dec 2026"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Credits_only_credited_complaints_not_booked_yet()
    {
        var organizationId = Guid.NewGuid();
        var credited = new ResolvedComplaintInfo(Guid.NewGuid(), organizationId, true, 120, "টমেটো", "Tomato", _timeProvider.Now);
        var bookedBefore = new ResolvedComplaintInfo(Guid.NewGuid(), organizationId, true, 50, "আলু", "Potato", _timeProvider.Now);
        var rejected = new ResolvedComplaintInfo(Guid.NewGuid(), organizationId, false, null, "ডিম", "Eggs", _timeProvider.Now);
        _complaintLookup.ListResolvedAsync(_timeProvider.Now.AddDays(-30), Arg.Any<CancellationToken>()).Returns([credited, bookedBefore, rejected]);
        _ledgerRepository.ListExistingReferencesAsync(JournalType.ComplaintCredit, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([bookedBefore.ComplaintId]);

        var booked = await _service.CreditComplaintsAsync(CancellationToken.None);

        Assert.Equal(1, booked);
        _ledgerRepository.Received(1).Add(Arg.Is<Journal>(j =>
            j.Type == JournalType.ComplaintCredit
            && j.ReferenceId == credited.ComplaintId
            && j.Description == "Complaint credit: Tomato"
            && j.Entries.Any(e => e.Account == LedgerAccount.BuyerWallet && e.OwnerId == organizationId && e.Amount == 120)));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Nothing_delivered_saves_nothing()
    {
        _deliveryLookup.ListDeliveredAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([]);

        var charged = await _service.ChargeDeliveredOrdersAsync(CancellationToken.None);

        Assert.Equal(0, charged);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
