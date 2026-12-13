using FosolHat.Domain.Common;

namespace FosolHat.Domain.Money;

/// <summary>
/// One money movement in the ledger: two or more <see cref="LedgerEntry"/> rows that add up to 0.
/// <b>Append-only:</b> a journal is never changed or deleted; a mistake is fixed with a new journal (an adjustment).
/// Create journals with the static methods (<see cref="TopUp"/>, <see cref="DeliveryCharge"/>, ...), which know which accounts each kind of movement uses.
/// </summary>
public class Journal : Entity
{
    /// <summary>Largest amount of one movement (BDT).</summary>
    public const decimal MaxAmount = 10_000_000m;

    private readonly List<LedgerEntry> _entries = new();

    // Needed by EF Core to load journals from the database.
    private Journal()
    {
        Description = "";
    }

    private Journal(JournalType type, Guid? referenceId, string description, Guid? createdByUserId, DateTimeOffset now)
    {
        Type = type;
        ReferenceId = referenceId;
        Description = description;
        CreatedByUserId = createdByUserId;
        CreatedAt = now;
    }

    public JournalType Type { get; private set; }

    /// <summary>
    /// What it is about: the delivery (DeliveryCharge), the payout (FarmerPayout), the complaint (ComplaintCredit) or the
    /// online top-up (TopUp paid online); null otherwise.
    /// Unique per type, so a job that runs twice never charges or pays twice.
    /// </summary>
    public Guid? ReferenceId { get; private set; }

    /// <summary>Shown in wallet histories, e.g. "bKash TX 8F3K2L" or "Delivery of 12 Dec".</summary>
    public string Description { get; private set; }

    /// <summary>The ops user who recorded it; null when a job created it.</summary>
    public Guid? CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<LedgerEntry> Entries => _entries;

    /// <summary>A buyer paid <paramref name="amount"/> into their wallet (recorded by ops).</summary>
    public static Journal TopUp(
        Guid organizationId, decimal amount, TopUpMethod method, string? reference, Guid userId, DateTimeOffset now)
    {
        CheckAmount(amount);

        var description = method switch
        {
            TopUpMethod.Bkash => "bKash",
            TopUpMethod.Nagad => "Nagad",
            TopUpMethod.BankTransfer => "Bank transfer",
            _ => "Cash",
        };
        var trimmedReference = reference?.Trim();
        if (!string.IsNullOrEmpty(trimmedReference))
        {
            description += " · " + trimmedReference;
        }

        var journal = new Journal(JournalType.TopUp, null, description, userId, now);
        journal.Move(LedgerAccount.PaymentsReceived, null, LedgerAccount.BuyerWallet, organizationId, amount);
        return journal;
    }

    /// <summary>
    /// A buyer paid into their wallet online (bKash or Nagad). The top-up is the reference, so the same payment
    /// can never be booked twice.
    /// </summary>
    public static Journal OnlineTopUp(Guid organizationId, Guid onlineTopUpId, decimal amount, PaymentProvider provider, string transactionId, DateTimeOffset now)
    {
        CheckAmount(amount);

        var providerName = provider == PaymentProvider.Bkash ? "bKash" : "Nagad";
        var description = $"{providerName} (online) · {transactionId}";

        var journal = new Journal(JournalType.TopUp, onlineTopUpId, description, null, now);
        journal.Move(LedgerAccount.PaymentsReceived, null, LedgerAccount.BuyerWallet, organizationId, amount);
        return journal;
    }

    /// <summary>A delivered order is charged to the buyer's wallet: what they accepted at the door.</summary>
    public static Journal DeliveryCharge(Guid organizationId, Guid deliveryId, decimal amount, string description, DateTimeOffset now)
    {
        CheckAmount(amount);

        var journal = new Journal(JournalType.DeliveryCharge, deliveryId, description, null, now);
        journal.Move(LedgerAccount.BuyerWallet, organizationId, LedgerAccount.Sales, null, amount);
        return journal;
    }

    /// <summary>Money back to the buyer's wallet for a credited complaint.</summary>
    public static Journal ComplaintCredit(Guid organizationId, Guid complaintId, decimal amount, string description, DateTimeOffset now)
    {
        CheckAmount(amount);

        var journal = new Journal(JournalType.ComplaintCredit, complaintId, description, null, now);
        journal.Move(LedgerAccount.Refunds, null, LedgerAccount.BuyerWallet, organizationId, amount);
        return journal;
    }

    /// <summary>A farmer was paid for a week's harvest.</summary>
    public static Journal FarmerPayout(Guid farmerId, Guid payoutId, decimal amount, string description, Guid userId, DateTimeOffset now)
    {
        CheckAmount(amount);

        var journal = new Journal(JournalType.FarmerPayout, payoutId, description, userId, now);
        journal.Move(LedgerAccount.PaymentsSent, null, LedgerAccount.FarmerPurchases, farmerId, amount);
        return journal;
    }

    /// <summary>
    /// Ops correct a wallet by hand: a positive amount adds money to it, a negative one takes money away.
    /// The reason is required (2–200 characters), so the history explains itself.
    /// </summary>
    public static Journal Adjustment(Guid organizationId, decimal amount, string reason, Guid userId, DateTimeOffset now)
    {
        // Not CheckAmount: an adjustment may take money out, so "must be more than 0" would be the wrong message.
        if (amount == 0 || Math.Abs(amount) > MaxAmount || decimal.Round(amount, 2) != amount)
        {
            throw new BusinessRuleException(
                "money.invalid_amount",
                $"The amount can't be 0. Use a plus amount to add money or a minus amount to take it out, at most {MaxAmount:0} " +
                "either way, with at most 2 decimal places.");
        }

        var trimmedReason = reason.Trim();
        if (trimmedReason.Length < 2 || trimmedReason.Length > 200)
        {
            throw new BusinessRuleException("money.reason_required", "Write why the wallet is corrected (2–200 characters).");
        }

        var journal = new Journal(JournalType.Adjustment, null, trimmedReason, userId, now);
        if (amount > 0)
        {
            journal.Move(LedgerAccount.Adjustments, null, LedgerAccount.BuyerWallet, organizationId, amount);
        }
        else
        {
            journal.Move(LedgerAccount.BuyerWallet, organizationId, LedgerAccount.Adjustments, null, -amount);
        }

        return journal;
    }

    // Takes the amount from one account and adds it to another: two entries that add up to 0.
    private void Move(LedgerAccount fromAccount, Guid? fromOwnerId, LedgerAccount toAccount, Guid? toOwnerId, decimal amount)
    {
        _entries.Add(new LedgerEntry(fromAccount, fromOwnerId, -amount));
        _entries.Add(new LedgerEntry(toAccount, toOwnerId, amount));
    }

    private static void CheckAmount(decimal amount)
    {
        if (amount <= 0 || amount > MaxAmount || decimal.Round(amount, 2) != amount)
        {
            throw new BusinessRuleException(
                "money.invalid_amount", $"The amount must be more than 0 and at most {MaxAmount:0}, with at most 2 decimal places.");
        }
    }
}
