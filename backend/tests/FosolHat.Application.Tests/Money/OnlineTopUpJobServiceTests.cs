using FosolHat.Application.Money.Interfaces;
using FosolHat.Application.Money.Services;
using FosolHat.Domain.Money;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace FosolHat.Application.Tests.Money;

public class OnlineTopUpJobServiceTests
{
    private readonly IOnlineTopUpRepository _topUpRepository = Substitute.For<IOnlineTopUpRepository>();
    private readonly ILedgerRepository _ledgerRepository = Substitute.For<ILedgerRepository>();
    private readonly IMoneyUnitOfWork _unitOfWork = Substitute.For<IMoneyUnitOfWork>();
    private readonly IPaymentGateway _nagad = Substitute.For<IPaymentGateway>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly OnlineTopUpJobService _service;

    public OnlineTopUpJobServiceTests()
    {
        _nagad.Provider.Returns(PaymentProvider.Nagad);
        var checker = new OnlineTopUpChecker([_nagad], _ledgerRepository, _timeProvider, NullLogger<OnlineTopUpChecker>.Instance);
        _service = new OnlineTopUpJobService(_topUpRepository, _unitOfWork, checker, _timeProvider, NullLogger<OnlineTopUpJobService>.Instance);
    }

    private OnlineTopUp TopUpStarted(TimeSpan ago)
    {
        var topUp = new OnlineTopUp(Guid.NewGuid(), Guid.NewGuid(), PaymentProvider.Nagad, 1000, _timeProvider.Now - ago);
        topUp.SetProviderPaymentId("NG-REF");
        return topUp;
    }

    [Fact]
    public async Task A_top_up_paid_while_the_buyer_was_away_is_booked()
    {
        var topUp = TopUpStarted(TimeSpan.FromMinutes(10));
        _topUpRepository.ListPendingAsync(_timeProvider.Now.AddMinutes(-5), Arg.Any<CancellationToken>()).Returns([topUp]);
        _nagad.CheckAsync(topUp, null, Arg.Any<CancellationToken>()).Returns(PaymentCheckResult.Paid("NG77", 1000));

        var changed = await _service.CheckPendingTopUpsAsync(CancellationToken.None);

        Assert.Equal(1, changed);
        Assert.Equal(OnlineTopUpStatus.Completed, topUp.Status);
        _ledgerRepository.Received(1).Add(Arg.Is<Journal>(j => j.ReferenceId == topUp.Id));
    }

    [Fact]
    public async Task A_top_up_still_pending_after_two_hours_expires()
    {
        var topUp = TopUpStarted(TimeSpan.FromHours(3));
        _topUpRepository.ListPendingAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([topUp]);
        _nagad.CheckAsync(topUp, null, Arg.Any<CancellationToken>()).Returns(PaymentCheckResult.StillPending());

        await _service.CheckPendingTopUpsAsync(CancellationToken.None);

        Assert.Equal(OnlineTopUpStatus.Failed, topUp.Status);
        Assert.StartsWith("Expired", topUp.FailureReason);
    }

    [Fact]
    public async Task One_provider_error_does_not_stop_the_others()
    {
        var broken = TopUpStarted(TimeSpan.FromMinutes(10));
        var paid = TopUpStarted(TimeSpan.FromMinutes(10));
        _topUpRepository.ListPendingAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([broken, paid]);
        _nagad.CheckAsync(broken, null, Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("timeout"));
        _nagad.CheckAsync(paid, null, Arg.Any<CancellationToken>()).Returns(PaymentCheckResult.Paid("NG78", 1000));

        var changed = await _service.CheckPendingTopUpsAsync(CancellationToken.None);

        Assert.Equal(1, changed);
        Assert.Equal(OnlineTopUpStatus.Pending, broken.Status);
        Assert.Equal(OnlineTopUpStatus.Completed, paid.Status);
    }
}
