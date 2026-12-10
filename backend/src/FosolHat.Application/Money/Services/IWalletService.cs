using FosolHat.Application.Money.Dtos;

namespace FosolHat.Application.Money.Services;

/// <summary>Buyers: their organization's wallet.</summary>
public interface IWalletService
{
    /// <summary>The caller's organization's wallet. Throws NotFoundException (wallet.no_organization) if they have none.</summary>
    Task<WalletDto> GetMyWalletAsync(CancellationToken cancellationToken);
}
