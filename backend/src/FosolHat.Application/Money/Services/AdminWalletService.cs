using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Services;

public class AdminWalletService : IAdminWalletService
{
    private readonly ILedgerRepository _ledgerRepository;
    private readonly WalletDtoBuilder _walletDtoBuilder;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly ICurrentUser _currentUser;
    private readonly IMoneyUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public AdminWalletService(
        ILedgerRepository ledgerRepository,
        WalletDtoBuilder walletDtoBuilder,
        IOrganizationLookup organizationLookup,
        ICurrentUser currentUser,
        IMoneyUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _ledgerRepository = ledgerRepository;
        _walletDtoBuilder = walletDtoBuilder;
        _organizationLookup = organizationLookup;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<WalletSummaryDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var balances = await _ledgerRepository.ListBalancesAsync(LedgerAccount.BuyerWallet, cancellationToken);
        var organizations = await _organizationLookup.ListByIdsAsync(balances.Keys.ToList(), cancellationToken);

        var result = new List<WalletSummaryDto>();
        foreach (var (organizationId, balance) in balances)
        {
            var organization = organizations.Find(o => o.Id == organizationId);
            result.Add(new WalletSummaryDto(organizationId, organization?.Name, organization?.Area, balance));
        }

        return result.OrderBy(w => w.Balance).ThenBy(w => w.OrganizationName).ToList();
    }

    public async Task<WalletDto> GetAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var organization = await LoadOrganizationAsync(organizationId, cancellationToken);
        return await _walletDtoBuilder.BuildAsync(organization.Id, organization.Name, cancellationToken);
    }

    public async Task<WalletDto> TopUpAsync(Guid organizationId, TopUpRequest request, CancellationToken cancellationToken)
    {
        var organization = await LoadOrganizationAsync(organizationId, cancellationToken);

        var journal = Journal.TopUp(
            organization.Id, request.Amount, request.Method, request.Reference, GetUserId(), _timeProvider.GetUtcNow());
        _ledgerRepository.Add(journal);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _walletDtoBuilder.BuildAsync(organization.Id, organization.Name, cancellationToken);
    }

    public async Task<WalletDto> AdjustAsync(Guid organizationId, AdjustWalletRequest request, CancellationToken cancellationToken)
    {
        var organization = await LoadOrganizationAsync(organizationId, cancellationToken);

        var journal = Journal.Adjustment(organization.Id, request.Amount, request.Reason, GetUserId(), _timeProvider.GetUtcNow());
        _ledgerRepository.Add(journal);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _walletDtoBuilder.BuildAsync(organization.Id, organization.Name, cancellationToken);
    }

    private async Task<OrganizationInfo> LoadOrganizationAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var organizations = await _organizationLookup.ListByIdsAsync([organizationId], cancellationToken);
        if (organizations.Count == 0)
        {
            throw new NotFoundException("organization.not_found", "There is no organization with this id.");
        }

        return organizations[0];
    }

    private Guid GetUserId()
    {
        // The controller only lets logged-in ops in, so this only happens if it is called from somewhere else.
        if (_currentUser.UserId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in first.");
        }

        return _currentUser.UserId.Value;
    }
}
