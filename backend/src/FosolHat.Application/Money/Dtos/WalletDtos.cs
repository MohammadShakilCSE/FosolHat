using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Dtos;

/// <summary>A buyer organization's wallet: the balance and the latest movements.</summary>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="OrganizationName">Its name, or null if it no longer exists.</param>
/// <param name="Balance">BDT. Positive = money the buyer has with us; negative = the buyer owes us.</param>
/// <param name="Entries">The latest 100 movements, newest first.</param>
/// <param name="Terms">Prepaid or credit, with the limit and what is still available.</param>
public record WalletDto(Guid OrganizationId, string? OrganizationName, decimal Balance, List<WalletEntryDto> Entries, CreditTermsDto Terms);

/// <summary>One movement in a wallet.</summary>
/// <param name="JournalId">The ledger journal.</param>
/// <param name="Type">TopUp, DeliveryCharge, Adjustment or ComplaintCredit.</param>
/// <param name="Description">E.g. "bKash · TX 8F3K2L" or "Delivery on 12 Dec 2026".</param>
/// <param name="Amount">BDT. Positive = money in, negative = money out.</param>
/// <param name="CreatedAt">When it was recorded (UTC).</param>
public record WalletEntryDto(Guid JournalId, JournalType Type, string Description, decimal Amount, DateTimeOffset CreatedAt);

/// <summary>A wallet in the ops list.</summary>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="OrganizationName">Its name, or null if it no longer exists.</param>
/// <param name="Area">Its area, or null.</param>
/// <param name="Balance">BDT. Negative = the buyer owes us.</param>
public record WalletSummaryDto(Guid OrganizationId, string? OrganizationName, string? Area, decimal Balance);

/// <summary>Money a buyer paid into their wallet, recorded by ops.</summary>
/// <param name="Amount">BDT, more than 0, at most 2 decimals.</param>
/// <param name="Method">Cash, Bkash, Nagad or BankTransfer.</param>
/// <param name="Reference">Optional, e.g. the bKash transaction id.</param>
public record TopUpRequest(
    [Range(0.01, 10_000_000)] decimal Amount,
    [EnumDataType(typeof(TopUpMethod))] TopUpMethod Method,
    [StringLength(100)] string? Reference);

/// <summary>A manual correction of a wallet.</summary>
/// <param name="Amount">BDT. Positive adds money to the wallet, negative takes it away. Not 0.</param>
/// <param name="Reason">Why, shown in the wallet history (2–200 characters).</param>
public record AdjustWalletRequest(
    [Range(-10_000_000, 10_000_000)] decimal Amount,
    [Required, StringLength(200, MinimumLength = 2)] string Reason);
