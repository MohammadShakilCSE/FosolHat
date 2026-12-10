using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;

namespace FosolHat.Application.Money.Services;

public class WalletService : IWalletService
{
    private readonly WalletDtoBuilder _walletDtoBuilder;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly ICurrentUser _currentUser;

    public WalletService(WalletDtoBuilder walletDtoBuilder, IOrganizationLookup organizationLookup, ICurrentUser currentUser)
    {
        _walletDtoBuilder = walletDtoBuilder;
        _organizationLookup = organizationLookup;
        _currentUser = currentUser;
    }

    public async Task<WalletDto> GetMyWalletAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.UserId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in first.");
        }

        var organization = await _organizationLookup.GetForUserAsync(_currentUser.UserId.Value, cancellationToken);
        if (organization == null)
        {
            throw new NotFoundException("wallet.no_organization", "Set up your business or household first: the wallet belongs to it.");
        }

        return await _walletDtoBuilder.BuildAsync(organization.Id, organization.Name, cancellationToken);
    }
}
