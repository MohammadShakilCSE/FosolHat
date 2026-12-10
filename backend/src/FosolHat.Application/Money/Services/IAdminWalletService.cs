using FosolHat.Application.Money.Dtos;

namespace FosolHat.Application.Money.Services;

/// <summary>Ops: buyers' wallets, top-ups received and corrections.</summary>
public interface IAdminWalletService
{
    /// <summary>Every wallet with at least one movement, lowest balance (most owed) first.</summary>
    Task<List<WalletSummaryDto>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>One organization's wallet (an empty one if nothing happened yet). Throws NotFoundException (organization.not_found).</summary>
    Task<WalletDto> GetAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>
    /// Records money the buyer paid (cash, bKash, bank). Throws NotFoundException (organization.not_found) and
    /// BusinessRuleException (money.invalid_amount).
    /// </summary>
    Task<WalletDto> TopUpAsync(Guid organizationId, TopUpRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Corrects the wallet by hand. Throws NotFoundException (organization.not_found) and BusinessRuleException
    /// (money.invalid_amount, money.reason_required).
    /// </summary>
    Task<WalletDto> AdjustAsync(Guid organizationId, AdjustWalletRequest request, CancellationToken cancellationToken);
}
