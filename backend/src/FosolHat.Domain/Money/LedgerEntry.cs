using FosolHat.Domain.Common;

namespace FosolHat.Domain.Money;

/// <summary>
/// One line of a <see cref="Journal"/>: an amount added to (positive) or taken from (negative) one account.
/// <b>Append-only:</b> never changed or deleted. Created only through its journal.
/// </summary>
public class LedgerEntry : Entity
{
    // Needed by EF Core to load entries from the database.
    private LedgerEntry()
    {
    }

    internal LedgerEntry(LedgerAccount account, Guid? ownerId, decimal amount)
    {
        Account = account;
        OwnerId = ownerId;
        Amount = amount;
    }

    public LedgerAccount Account { get; private set; }

    /// <summary>The organization (BuyerWallet) or farmer (FarmerPurchases) the account belongs to; null for the shared accounts.</summary>
    public Guid? OwnerId { get; private set; }

    /// <summary>BDT, 2 decimals. Positive adds to the account, negative takes from it.</summary>
    public decimal Amount { get; private set; }
}
