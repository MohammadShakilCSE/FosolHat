using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Application.Money.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Money;

public class AdminWalletServiceTests
{
    private readonly ILedgerRepository _ledgerRepository = Substitute.For<ILedgerRepository>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMoneyUnitOfWork _unitOfWork = Substitute.For<IMoneyUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly AdminWalletService _service;

    private readonly OrganizationInfo _spiceGarden = new(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5", "Dhanmondi", DeliverySlot.Morning);
    private readonly OrganizationInfo _greenShop = new(Guid.NewGuid(), "Green Shop", Market.Dhaka, "+8801722222222", "Shop 3", "Banani", DeliverySlot.Morning);

    public AdminWalletServiceTests()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());
        // Like the real lookup: returns the known organizations among the ids asked for.
        _organizationLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var ids = callInfo.Arg<IReadOnlyCollection<Guid>>();
                return new List<OrganizationInfo> { _spiceGarden, _greenShop }.Where(o => ids.Contains(o.Id)).ToList();
            });
        _ledgerRepository.ListJournalsAsync(Arg.Any<LedgerAccount>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);

        _service = new AdminWalletService(
            _ledgerRepository, new WalletDtoBuilder(_ledgerRepository, Substitute.For<ICreditTermsRepository>(), Substitute.For<IInvoiceRepository>(), TimeProvider.System), _organizationLookup, _currentUser, _unitOfWork, _timeProvider);
    }

    [Fact]
    public async Task The_list_shows_who_owes_most_first()
    {
        _ledgerRepository.ListBalancesAsync(LedgerAccount.BuyerWallet, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, decimal> { [_spiceGarden.Id] = 500, [_greenShop.Id] = -1200 });

        var result = await _service.GetAllAsync(CancellationToken.None);

        Assert.Equal(["Green Shop", "Spice Garden"], result.Select(w => w.OrganizationName));
        Assert.Equal(-1200, result[0].Balance);
    }

    [Fact]
    public async Task TopUp_adds_a_journal_and_saves()
    {
        _ledgerRepository.GetBalanceAsync(LedgerAccount.BuyerWallet, _spiceGarden.Id, Arg.Any<CancellationToken>()).Returns(2000);

        var result = await _service.TopUpAsync(_spiceGarden.Id, new TopUpRequest(2000, TopUpMethod.Cash, null), CancellationToken.None);

        Assert.Equal(2000, result.Balance);
        Assert.Equal("Spice Garden", result.OrganizationName);
        _ledgerRepository.Received(1).Add(Arg.Is<Journal>(j => j.Type == JournalType.TopUp));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_organization_is_not_found()
    {
        _organizationLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.AdjustAsync(Guid.NewGuid(), new AdjustWalletRequest(10, "Fix"), CancellationToken.None));
        Assert.Equal("organization.not_found", exception.Code);
    }
}
