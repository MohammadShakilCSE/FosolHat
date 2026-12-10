using FosolHat.Domain.Common;

namespace FosolHat.Domain.Money;

/// <summary>
/// A weekly statement for a credit buyer, Monday to Sunday (Bangladesh time):
/// what they owed at the start (<see cref="OpeningBalance"/>), every delivery, payment and credit in the week
/// (<see cref="Lines"/>), and what they owe at the end (<see cref="AmountDue"/>, due on <see cref="DueDate"/>).
/// Like a credit card statement, the amount due includes earlier unpaid invoices. It is paid once the money paid in
/// after the week covers the amount due; so payments settle the oldest invoices first.
/// </summary>
public class Invoice : Entity
{
    private readonly List<InvoiceLine> _lines = new();

    // Needed by EF Core to load invoices from the database.
    private Invoice()
    {
        Number = "";
    }

    /// <param name="organizationId">The credit buyer.</param>
    /// <param name="periodStart">The Monday the week starts.</param>
    /// <param name="openingBalance">The wallet balance when the week started (negative = owed).</param>
    /// <param name="lines">The week's wallet movements, oldest first.</param>
    /// <param name="paymentDays">Days to pay, from the buyer's credit terms.</param>
    /// <param name="now">The current time (UTC): the issue time.</param>
    public Invoice(Guid organizationId, DateOnly periodStart, decimal openingBalance, IEnumerable<InvoiceLine> lines, int paymentDays, DateTimeOffset now)
    {
        if (periodStart.DayOfWeek != DayOfWeek.Monday)
        {
            throw new BusinessRuleException("invoice.period_not_a_week", "An invoice covers a week from Monday to Sunday.");
        }

        OrganizationId = organizationId;
        PeriodStart = periodStart;
        PeriodEnd = periodStart.AddDays(6);
        OpeningBalance = openingBalance;
        _lines.AddRange(lines);
        IssuedAt = now;
        DueDate = BangladeshTime.LocalDate(now).AddDays(paymentDays);

        // E.g. "INV-20261207-3F9A2C": the week and the organization, so it is unique and readable on the phone.
        Number = $"INV-{periodStart:yyyyMMdd}-{organizationId.ToString("N")[^6..].ToUpperInvariant()}";

        Charges = -_lines.Where(line => line.Amount < 0).Sum(line => line.Amount);
        PaymentsAndCredits = _lines.Where(line => line.Amount > 0).Sum(line => line.Amount);
        ClosingBalance = openingBalance + _lines.Sum(line => line.Amount);
        AmountDue = ClosingBalance < 0 ? -ClosingBalance : 0;

        if (AmountDue == 0)
        {
            // Nothing owed at the end of the week: the statement is for the records only.
            Status = InvoiceStatus.Paid;
            PaidAt = now;
        }
        else
        {
            Status = InvoiceStatus.Open;
        }
    }

    /// <summary>E.g. "INV-20261207-3F9A2C".</summary>
    public string Number { get; private set; }

    public Guid OrganizationId { get; private set; }

    /// <summary>The Monday the week starts.</summary>
    public DateOnly PeriodStart { get; private set; }

    /// <summary>The Sunday the week ends (included).</summary>
    public DateOnly PeriodEnd { get; private set; }

    /// <summary>Wallet balance when the week started (negative = owed).</summary>
    public decimal OpeningBalance { get; private set; }

    /// <summary>Wallet balance when the week ended (negative = owed).</summary>
    public decimal ClosingBalance { get; private set; }

    /// <summary>What the buyer owes at the end of the week (0 if nothing).</summary>
    public decimal AmountDue { get; private set; }

    public DateOnly DueDate { get; private set; }
    public DateTimeOffset IssuedAt { get; private set; }
    public InvoiceStatus Status { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

    public IReadOnlyList<InvoiceLine> Lines => _lines;

    // Stored (not added up from the lines) so lists can show them without loading every line.

    /// <summary>Delivered food and other charges in the week (a positive number).</summary>
    public decimal Charges { get; private set; }

    /// <summary>Money paid in and credits in the week.</summary>
    public decimal PaymentsAndCredits { get; private set; }

    /// <summary>True when it is still open after its due date.</summary>
    public bool IsOverdue(DateOnly today)
    {
        return Status == InvoiceStatus.Open && today > DueDate;
    }

    /// <summary>Marks the invoice paid when the money paid in since the week ended covers the amount due.</summary>
    /// <param name="moneyInSincePeriodEnd">Top-ups and credits into the wallet after the week ended (BDT).</param>
    /// <param name="now">The current time (UTC).</param>
    /// <returns>True if it became paid now.</returns>
    public bool MarkPaidIfCovered(decimal moneyInSincePeriodEnd, DateTimeOffset now)
    {
        if (Status != InvoiceStatus.Open || moneyInSincePeriodEnd < AmountDue)
        {
            return false;
        }

        Status = InvoiceStatus.Paid;
        PaidAt = now;
        return true;
    }
}
