using FosolHat.Application.Common;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Application.Money.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Money;

public class WalletServiceTests
{
    private readonly ILedgerRepository _ledgerRepository = Substitute.For<ILedgerRepository>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly WalletService _service;

    private readonly Guid _buyerId = Guid.NewGuid();
    private readonly OrganizationInfo _spiceGarden = new(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5", "Dhanmondi", DeliverySlot.Morning);

    public WalletServiceTests()
    {
        _currentUser.UserId.Returns(_buyerId);
        _service = new WalletService(new WalletDtoBuilder(_ledgerRepository, Substitute.For<ICreditTermsRepository>(), Substitute.For<IInvoiceRepository>(), TimeProvider.System), _organizationLookup, _currentUser);
    }

    [Fact]
    public async Task The_wallet_shows_the_wallets_side_of_each_movement()
    {
        var now = new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);
        _organizationLookup.GetForUserAsync(_buyerId, Arg.Any<CancellationToken>()).Returns(_spiceGarden);
        _ledgerRepository.GetBalanceAsync(LedgerAccount.BuyerWallet, _spiceGarden.Id, Arg.Any<CancellationToken>()).Returns(1070);
        _ledgerRepository.ListJournalsAsync(LedgerAccount.BuyerWallet, _spiceGarden.Id, 100, Arg.Any<CancellationToken>()).Returns([
            Journal.DeliveryCharge(_spiceGarden.Id, Guid.NewGuid(), 930, "Delivery on 12 Dec 2026", now),
            Journal.TopUp(_spiceGarden.Id, 2000, TopUpMethod.Cash, null, Guid.NewGuid(), now.AddDays(-1)),
        ]);

        var wallet = await _service.GetMyWalletAsync(CancellationToken.None);

        Assert.Equal(1070, wallet.Balance);
        Assert.Equal([-930m, 2000m], wallet.Entries.Select(e => e.Amount));
    }

    [Fact]
    public async Task A_buyer_without_an_organization_has_no_wallet()
    {
        _organizationLookup.GetForUserAsync(_buyerId, Arg.Any<CancellationToken>()).Returns((OrganizationInfo?)null);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.GetMyWalletAsync(CancellationToken.None));
        Assert.Equal("wallet.no_organization", exception.Code);
    }
}
