using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Dtos;

/// <summary>Who owes money, and for how long: one row per buyer whose wallet is below zero, largest debt first.</summary>
/// <param name="AsOf">Today (Bangladesh date): the ages are counted up to this day.</param>
/// <param name="Buyers">One row per buyer who owes money.</param>
/// <param name="Totals">The four age groups and the total, over all buyers.</param>
public record AgedDebtReportDto(DateOnly AsOf, List<AgedDebtRowDto> Buyers, AgedDebtAmountsDto Totals);

/// <summary>One buyer's debt.</summary>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="OrganizationName">Its name, or null if it no longer exists.</param>
/// <param name="ContactPhone">Its phone for deliveries (to call about payment), or null.</param>
/// <param name="Terms">Prepaid or Credit.</param>
/// <param name="CreditLimit">The credit limit (0 for prepaid buyers).</param>
/// <param name="Amounts">What they owe, by how long ago it was charged.</param>
/// <param name="OpenInvoices">How many of their invoices are still open (credit buyers).</param>
/// <param name="OldestDueDate">The due date of their oldest open invoice, or null.</param>
/// <param name="IsOverdue">True when an open invoice is past its due date.</param>
public record AgedDebtRowDto(
    Guid OrganizationId,
    string? OrganizationName,
    string? ContactPhone,
    PaymentTerms Terms,
    decimal CreditLimit,
    AgedDebtAmountsDto Amounts,
    int OpenInvoices,
    DateOnly? OldestDueDate,
    bool IsOverdue);

/// <summary>Money owed (BDT) by how long ago it was charged.</summary>
/// <param name="Days0To7">Charged in the last 7 days.</param>
/// <param name="Days8To30">8 to 30 days ago.</param>
/// <param name="Days31To60">31 to 60 days ago.</param>
/// <param name="Over60Days">More than 60 days ago.</param>
/// <param name="Total">All of it.</param>
public record AgedDebtAmountsDto(decimal Days0To7, decimal Days8To30, decimal Days31To60, decimal Over60Days, decimal Total);
