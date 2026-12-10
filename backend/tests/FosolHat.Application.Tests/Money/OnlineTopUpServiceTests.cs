using FosolHat.Application.Common;
using FosolHat.Application.Money;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Application.Money.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace FosolHat.Application.Tests.Money;

public class OnlineTopUpServiceTests
{
    private readonly IOnlineTopUpRepository _topUpRepository = Substitute.For<IOnlineTopUpRepository>();
    private readonly ILedgerRepository _ledgerRepository = Substitute.For<ILedgerRepository>();
    private readonly IMoneyUnitOfWork _unitOfWork = Substitute.For<IMoneyUnitOfWork>();
    private readonly IPaymentGateway _bkash = Substitute.For<IPaymentGateway>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly OnlineTopUpService _service;

    private readonly Guid _buyerId = Guid.NewGuid();
    private readonly OrganizationInfo _spiceGarden = new(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5", "Dhanmondi", DeliverySlot.Morning);

    public OnlineTopUpServiceTests()
    {
        _bkash.Provider.Returns(PaymentProvider.Bkash);
        _currentUser.UserId.Returns(_buyerId);
        _organizationLookup.GetForUserAsync(_buyerId, Arg.Any<CancellationToken>()).Returns(_spiceGarden);

        var gateways = new[] { _bkash };
        var checker = new OnlineTopUpChecker(gateways, _ledgerRepository, _timeProvider, NullLogger<OnlineTopUpChecker>.Instance);
        var settings = Options.Create(new OnlinePaymentSettings { WebsiteUrl = "https://fosolhat.com/" });

        _service = new OnlineTopUpService(
            _topUpRepository, _unitOfWork, checker, gateways, _organizationLookup, _currentUser, settings, _timeProvider,
            NullLogger<OnlineTopUpService>.Instance);
    }

    private OnlineTopUp PendingTopUp(Guid? organizationId = null)
    {
        var topUp = new OnlineTopUp(organizationId ?? _spiceGarden.Id, _buyerId, PaymentProvider.Bkash, 500, _timeProvider.Now);
        topUp.SetProviderPaymentId("BK-1");
        _topUpRepository.GetByIdAsync(topUp.Id, Arg.Any<CancellationToken>()).Returns(topUp);
        return topUp;
    }

    [Fact]
    public void Options_list_the_switched_on_providers()
    {
        var options = _service.GetOptions();

        Assert.Equal([PaymentProvider.Bkash], options.Providers);
        Assert.Equal(10, options.MinAmount);
    }

    [Fact]
    public async Task Start_creates_a_pending_top_up_and_returns_the_providers_page()
    {
        OnlineTopUp? added = null;
        _topUpRepository.Add(Arg.Do<OnlineTopUp>(topUp => added = topUp));
        _bkash.StartAsync(Arg.Any<PaymentStartRequest>(), Arg.Any<CancellationToken>())
            .Returns(new PaymentStartResult("BK-1", "https://pay.bka.sh/xyz"));

        var result = await _service.StartAsync(new StartTopUpRequest(PaymentProvider.Bkash, 500, "bn"), CancellationToken.None);

        Assert.Equal("https://pay.bka.sh/xyz", result.RedirectUrl);
        Assert.NotNull(added);
        Assert.Equal(OnlineTopUpStatus.Pending, added.Status);
        Assert.Equal("BK-1", added.ProviderPaymentId);
        await _bkash.Received(1).StartAsync(
            Arg.Is<PaymentStartRequest>(r => r.ReturnUrl == $"https://fosolhat.com/bn/wallet/top-up?id={added.Id}" && r.Amount == 500),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Start_with_a_switched_off_provider_is_refused()
    {
        var exception = await Assert.ThrowsAsync<BadRequestException>(
            () => _service.StartAsync(new StartTopUpRequest(PaymentProvider.Nagad, 500, "en"), CancellationToken.None));

        Assert.Equal("top_up.provider_off", exception.Code);
    }

    [Fact]
    public async Task Start_marks_the_top_up_failed_when_the_provider_is_down()
    {
        OnlineTopUp? added = null;
        _topUpRepository.Add(Arg.Do<OnlineTopUp>(topUp => added = topUp));
        _bkash.StartAsync(Arg.Any<PaymentStartRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("timeout"));

        var exception = await Assert.ThrowsAsync<ServiceUnavailableException>(
            () => _service.StartAsync(new StartTopUpRequest(PaymentProvider.Bkash, 500, "en"), CancellationToken.None));

        Assert.Equal("top_up.provider_unavailable", exception.Code);
        Assert.Equal(OnlineTopUpStatus.Failed, added!.Status);
    }

    [Fact]
    public async Task Confirm_books_a_paid_top_up_into_the_wallet()
    {
        var topUp = PendingTopUp();
        _bkash.CheckAsync(topUp, "success", Arg.Any<CancellationToken>()).Returns(PaymentCheckResult.Paid("TRX9", 500));

        var result = await _service.ConfirmAsync(topUp.Id, new ConfirmTopUpRequest("success"), CancellationToken.None);

        Assert.Equal(OnlineTopUpStatus.Completed, result.Status);
        Assert.Equal("TRX9", result.TransactionId);
        _ledgerRepository.Received(1).Add(Arg.Is<Journal>(j => j.ReferenceId == topUp.Id && j.Type == JournalType.TopUp));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Confirm_does_not_book_when_the_amount_differs()
    {
        var topUp = PendingTopUp();
        _bkash.CheckAsync(topUp, "success", Arg.Any<CancellationToken>()).Returns(PaymentCheckResult.Paid("TRX9", 50));

        var result = await _service.ConfirmAsync(topUp.Id, new ConfirmTopUpRequest("success"), CancellationToken.None);

        Assert.Equal(OnlineTopUpStatus.Failed, result.Status);
        _ledgerRepository.DidNotReceive().Add(Arg.Any<Journal>());
    }

    [Fact]
    public async Task Confirm_records_a_cancel()
    {
        var topUp = PendingTopUp();
        _bkash.CheckAsync(topUp, "cancel", Arg.Any<CancellationToken>()).Returns(PaymentCheckResult.Cancelled());

        var result = await _service.ConfirmAsync(topUp.Id, new ConfirmTopUpRequest("cancel"), CancellationToken.None);

        Assert.Equal(OnlineTopUpStatus.Cancelled, result.Status);
    }

    [Fact]
    public async Task Confirm_of_a_finished_top_up_does_not_ask_the_provider_again()
    {
        var topUp = PendingTopUp();
        topUp.Complete("TRX9", 500, _timeProvider.Now);

        var result = await _service.ConfirmAsync(topUp.Id, new ConfirmTopUpRequest("success"), CancellationToken.None);

        Assert.Equal(OnlineTopUpStatus.Completed, result.Status);
        await _bkash.DidNotReceive().CheckAsync(Arg.Any<OnlineTopUp>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Another_organizations_top_up_is_not_found()
    {
        var topUp = PendingTopUp(Guid.NewGuid());

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.ConfirmAsync(topUp.Id, new ConfirmTopUpRequest("success"), CancellationToken.None));

        Assert.Equal("top_up.not_found", exception.Code);
    }

    [Fact]
    public async Task Confirm_keeps_the_top_up_pending_when_the_provider_is_down()
    {
        var topUp = PendingTopUp();
        _bkash.CheckAsync(topUp, "success", Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("timeout"));

        var exception = await Assert.ThrowsAsync<ServiceUnavailableException>(
            () => _service.ConfirmAsync(topUp.Id, new ConfirmTopUpRequest("success"), CancellationToken.None));

        Assert.Equal("top_up.provider_unavailable", exception.Code);
        Assert.Equal(OnlineTopUpStatus.Pending, topUp.Status);
    }
}
