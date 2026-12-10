using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Dtos;

/// <summary>A buyer's payment terms.</summary>
/// <param name="Terms">Prepaid or Credit.</param>
/// <param name="CreditLimit">How much the buyer may owe (BDT); 0 for prepaid.</param>
/// <param name="PaymentDays">Days to pay an invoice; 0 for prepaid.</param>
/// <param name="AvailableCredit">For credit buyers: how much more they can owe now (limit minus what they owe, at least 0). Null for prepaid.</param>
/// <param name="HasOverdueInvoice">True when an invoice is still open after its due date (then a credit buyer can't add to orders).</param>
public record CreditTermsDto(PaymentTerms Terms, decimal CreditLimit, int PaymentDays, decimal? AvailableCredit, bool HasOverdueInvoice);

/// <summary>New payment terms for a buyer (ops).</summary>
/// <param name="Terms">Prepaid or Credit.</param>
/// <param name="CreditLimit">For Credit: more than 0, at most 1,000,000 (BDT). Ignored for Prepaid.</param>
/// <param name="PaymentDays">For Credit: 1 to 60. Ignored for Prepaid.</param>
public record SetCreditTermsRequest(
    [EnumDataType(typeof(PaymentTerms))] PaymentTerms Terms,
    [Range(0, 1_000_000)] decimal CreditLimit,
    [Range(0, 60)] int PaymentDays);

/// <summary>One movement on an invoice.</summary>
/// <param name="JournalId">The wallet movement (journal) it comes from.</param>
/// <param name="Date">The day (Bangladesh time).</param>
/// <param name="Type">DeliveryCharge, TopUp, ComplaintCredit or Adjustment.</param>
/// <param name="Description">E.g. "Delivery on 9 Dec 2026".</param>
/// <param name="Amount">Negative = charged, positive = paid in or credited.</param>
public record InvoiceLineDto(Guid JournalId, DateOnly Date, JournalType Type, string Description, decimal Amount);

/// <summary>A weekly invoice (statement) for a credit buyer.</summary>
/// <param name="Id">The invoice.</param>
/// <param name="Number">E.g. "INV-20261207-3F9A2C".</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="PeriodStart">The Monday the week starts.</param>
/// <param name="PeriodEnd">The Sunday it ends (included).</param>
/// <param name="IssuedAt">When it was issued (UTC).</param>
/// <param name="DueDate">Pay by this day.</param>
/// <param name="OpeningBalance">Wallet balance when the week started (negative = owed).</param>
/// <param name="Charges">Delivered food charged in the week.</param>
/// <param name="PaymentsAndCredits">Money paid in and credits in the week.</param>
/// <param name="ClosingBalance">Wallet balance when the week ended.</param>
/// <param name="AmountDue">What was owed at the end of the week (0 if nothing).</param>
/// <param name="Status">Open or Paid.</param>
/// <param name="IsOverdue">Open after the due date.</param>
/// <param name="PaidAt">When it became paid.</param>
/// <param name="Lines">The week's movements, oldest first (empty in lists for ops).</param>
public record InvoiceDto(
    Guid Id,
    string Number,
    Guid OrganizationId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateTimeOffset IssuedAt,
    DateOnly DueDate,
    decimal OpeningBalance,
    decimal Charges,
    decimal PaymentsAndCredits,
    decimal ClosingBalance,
    decimal AmountDue,
    InvoiceStatus Status,
    bool IsOverdue,
    DateTimeOffset? PaidAt,
    List<InvoiceLineDto> Lines)
{
    public static InvoiceDto From(Invoice invoice, DateOnly today, bool withLines)
    {
        var lines = new List<InvoiceLineDto>();
        if (withLines)
        {
            foreach (var line in invoice.Lines.OrderBy(l => l.Date))
            {
                lines.Add(new InvoiceLineDto(line.JournalId, line.Date, line.Type, line.Description, line.Amount));
            }
        }

        return new InvoiceDto(
            invoice.Id, invoice.Number, invoice.OrganizationId, invoice.PeriodStart, invoice.PeriodEnd, invoice.IssuedAt,
            invoice.DueDate, invoice.OpeningBalance, invoice.Charges, invoice.PaymentsAndCredits, invoice.ClosingBalance,
            invoice.AmountDue, invoice.Status, invoice.IsOverdue(today), invoice.PaidAt, lines);
    }
}

/// <summary>An invoice in the ops list, with the buyer's name.</summary>
/// <param name="Invoice">The invoice (without lines).</param>
/// <param name="OrganizationName">The buyer's name, or null if it no longer exists.</param>
public record AdminInvoiceDto(InvoiceDto Invoice, string? OrganizationName);

/// <summary>One invoice for ops, with its lines and who it is for (to print it or call about it).</summary>
/// <param name="Invoice">The invoice, with its lines.</param>
/// <param name="OrganizationName">The buyer's name, or null if it no longer exists.</param>
/// <param name="ContactPhone">The buyer's phone for deliveries, or null.</param>
/// <param name="DeliveryAddress">The buyer's address, or null.</param>
/// <param name="Area">The buyer's area, or null.</param>
public record AdminInvoiceDetailDto(
    InvoiceDto Invoice, string? OrganizationName, string? ContactPhone, string? DeliveryAddress, string? Area);

/// <summary>What issuing invoices did.</summary>
/// <param name="Issued">New invoices.</param>
/// <param name="PeriodStart">The Monday of the week they cover.</param>
public record IssueInvoicesResultDto(int Issued, DateOnly PeriodStart);

/// <summary>One invoice ready to print: the invoice with its lines, and who it is addressed to.</summary>
/// <param name="Invoice">The invoice with its lines.</param>
/// <param name="OrganizationName">The buyer's business or household name.</param>
/// <param name="DeliveryAddress">The buyer's address.</param>
/// <param name="Area">The buyer's area, e.g. "Gulshan".</param>
/// <param name="ContactPhone">The buyer's contact phone.</param>
public record InvoiceDocumentDto(InvoiceDto Invoice, string OrganizationName, string DeliveryAddress, string Area, string ContactPhone);
