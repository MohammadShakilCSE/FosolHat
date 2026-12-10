namespace FosolHat.Application.Common;

/// <summary>
/// Read-only facts about buyer wallets, for business areas other than Money (Notifications: "payment received").
/// Implemented by Money (Infrastructure/Money/WalletLookup.cs).
/// </summary>
public interface IWalletLookup
{
    /// <summary>Money paid into buyer wallets (top-ups: online, or recorded by ops) since <paramref name="since"/>.</summary>
    Task<List<PaymentReceivedInfo>> ListPaymentsSinceAsync(DateTimeOffset since, CancellationToken cancellationToken);
}

/// <summary>A payment into a buyer's wallet.</summary>
/// <param name="JournalId">The top-up journal.</param>
/// <param name="OrganizationId">Whose wallet.</param>
/// <param name="Amount">How much was paid in (BDT).</param>
/// <param name="BalanceNow">The wallet balance now (BDT); negative = still owed.</param>
public record PaymentReceivedInfo(Guid JournalId, Guid OrganizationId, decimal Amount, decimal BalanceNow);
