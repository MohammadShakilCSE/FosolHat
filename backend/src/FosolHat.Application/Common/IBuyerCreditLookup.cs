namespace FosolHat.Application.Common;

/// <summary>
/// How other business areas (Ordering) read a buyer's payment terms and balance. Implemented by Money
/// (Infrastructure/Money/BuyerCreditLookup.cs).
/// </summary>
public interface IBuyerCreditLookup
{
    /// <summary>The organization's terms and wallet balance. Organizations without terms are prepaid.</summary>
    Task<BuyerCreditInfo> GetAsync(Guid organizationId, CancellationToken cancellationToken);
}

/// <summary>A buyer's credit position.</summary>
/// <param name="IsOnCredit">True for credit terms; false for prepaid.</param>
/// <param name="Balance">Wallet balance (BDT); negative = owed.</param>
/// <param name="CreditLimit">How much the buyer may owe (0 for prepaid).</param>
/// <param name="HasOverdueInvoice">True when an invoice is still open after its due date.</param>
public record BuyerCreditInfo(bool IsOnCredit, decimal Balance, decimal CreditLimit, bool HasOverdueInvoice);
