using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Dtos;

/// <summary>
/// One cycle (week) in money: what buyers ordered and were sold, what was bought from farmers, and the difference.
/// </summary>
/// <param name="CycleId">The cycle.</param>
/// <param name="CycleName">"Main · opened 7 Dec 2026"-style name: the schedule's name.</param>
/// <param name="OpenDate">The day the cycle opened (Bangladesh date).</param>
/// <param name="Summary">The totals.</param>
/// <param name="Products">One row per product that was ordered, delivered or bought, largest sales first.</param>
public record CycleReportDto(Guid CycleId, string CycleName, DateOnly OpenDate, CycleReportSummaryDto Summary, List<CycleReportProductDto> Products);

/// <summary>A cycle's totals (BDT).</summary>
/// <param name="DeliveriesDelivered">Deliveries handed over to buyers.</param>
/// <param name="Sales">What buyers pay for what they accepted at the door (the delivered totals).</param>
/// <param name="SalesCharged">The part of <paramref name="Sales"/> already charged to the wallets (in the ledger's Sales account).</param>
/// <param name="FarmerPurchases">What farmers earned for the weighed harvest (grade A with premium, grade B).</param>
/// <param name="PayoutStatus">The cycle's farmer payout batch: null if not built yet, otherwise Draft or Paid.</param>
/// <param name="FarmerPayoutsPaid">What has been paid out to farmers for this cycle (0 until the batch is marked paid).</param>
/// <param name="GrossMargin">Sales − farmer purchases. Delivery, packing and other costs are not included.</param>
/// <param name="GrossMarginPercent">Gross margin as a percentage of sales, or null when there are no sales.</param>
public record CycleReportSummaryDto(
    int DeliveriesDelivered,
    decimal Sales,
    decimal SalesCharged,
    decimal FarmerPurchases,
    PayoutBatchStatus? PayoutStatus,
    decimal FarmerPayoutsPaid,
    decimal GrossMargin,
    decimal? GrossMarginPercent);

/// <summary>One product in a cycle.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="OrderedQuantity">Ordered by buyers (draft, on hold and locked orders).</param>
/// <param name="DeliveredQuantity">Accepted by buyers at the door.</param>
/// <param name="Sales">What buyers pay for it (BDT).</param>
/// <param name="BoughtQuantity">Weighed as grade A or B (what farmers are paid for).</param>
/// <param name="RejectedQuantity">Weighed and rejected.</param>
/// <param name="FarmerPurchases">What farmers earned for it (BDT).</param>
/// <param name="GrossMargin">Sales − farmer purchases (BDT).</param>
public record CycleReportProductDto(
    Guid ProductId,
    string NameEn,
    string NameBn,
    string Unit,
    decimal OrderedQuantity,
    decimal DeliveredQuantity,
    decimal Sales,
    decimal BoughtQuantity,
    decimal RejectedQuantity,
    decimal FarmerPurchases,
    decimal GrossMargin);
