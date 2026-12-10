using FosolHat.Domain.Common;

namespace FosolHat.Domain.Money;

/// <summary>One wallet movement in the invoice's week, copied from the ledger when the invoice was issued.</summary>
public class InvoiceLine : Entity
{
    // Needed by EF Core to load lines from the database.
    private InvoiceLine()
    {
        Description = "";
    }

    /// <param name="journalId">The ledger journal it was copied from.</param>
    /// <param name="date">The day it happened (Bangladesh time).</param>
    /// <param name="type">DeliveryCharge, TopUp, ComplaintCredit or Adjustment.</param>
    /// <param name="description">E.g. "Delivery on 9 Dec 2026".</param>
    /// <param name="amount">The wallet's side: negative = charged, positive = paid in or credited.</param>
    public InvoiceLine(Guid journalId, DateOnly date, JournalType type, string description, decimal amount)
    {
        JournalId = journalId;
        Date = date;
        Type = type;
        Description = description;
        Amount = amount;
    }

    public Guid JournalId { get; private set; }
    public DateOnly Date { get; private set; }
    public JournalType Type { get; private set; }
    public string Description { get; private set; }
    public decimal Amount { get; private set; }
}
