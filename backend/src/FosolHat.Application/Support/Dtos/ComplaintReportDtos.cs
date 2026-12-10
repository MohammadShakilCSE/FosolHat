namespace FosolHat.Application.Support.Dtos;

/// <summary>
/// Complaints in a period, grouped to find quality problems at the source: per product, per hub and per farmer.
/// Rejected complaints only appear in <see cref="ComplaintReportSummaryDto"/>: they were judged unfounded, so they
/// don't count against a product, hub or farmer.
/// </summary>
/// <param name="From">First day (Bangladesh date), included.</param>
/// <param name="To">Last day (Bangladesh date), included.</param>
/// <param name="Summary">Totals for the period.</param>
/// <param name="Products">Per product, most complaints first.</param>
/// <param name="Hubs">Per packing hub with deliveries or complaints in the period, highest complaint rate first.</param>
/// <param name="Farmers">Per farmer the complained products can have come from; farmers who were the only source first.</param>
/// <param name="Months">The trend: the 6 calendar months up to the month of <paramref name="To"/>, oldest first (empty months included).</param>
public record ComplaintReportDto(
    DateOnly From,
    DateOnly To,
    ComplaintReportSummaryDto Summary,
    List<ComplaintReportProductDto> Products,
    List<ComplaintReportHubDto> Hubs,
    List<ComplaintReportFarmerDto> Farmers,
    List<ComplaintReportMonthDto> Months);

/// <summary>Totals of a complaint report.</summary>
/// <param name="Total">Every complaint reported in the period.</param>
/// <param name="Open">Not handled yet.</param>
/// <param name="Credited">Money given back.</param>
/// <param name="Rejected">Judged unfounded.</param>
/// <param name="ClaimedAmount">What the buyers claimed (BDT), all complaints.</param>
/// <param name="CreditedAmount">What was given back (BDT).</param>
/// <param name="WithoutKnownFarmer">Counted complaints (open or credited) whose product can't be traced to a farmer.</param>
public record ComplaintReportSummaryDto(
    int Total,
    int Open,
    int Credited,
    int Rejected,
    decimal ClaimedAmount,
    decimal CreditedAmount,
    int WithoutKnownFarmer);

/// <summary>Open and credited complaints about one product.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="ProductNameBn">Name in Bangla.</param>
/// <param name="ProductNameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Complaints">How many complaints.</param>
/// <param name="Quantity">How much of it the buyers complained about.</param>
/// <param name="DeliveredQuantity">How much of it buyers accepted at the door in the period.</param>
/// <param name="ComplaintRatePercent">
/// <paramref name="Quantity"/> as a percentage of <paramref name="DeliveredQuantity"/> (1 decimal), or null when none
/// was delivered in the period (e.g. delivered just before it started).
/// </param>
/// <param name="CreditedAmount">What was given back for it (BDT).</param>
/// <param name="BadQuality">Complaints with reason BadQuality.</param>
/// <param name="Damaged">Complaints with reason Damaged.</param>
/// <param name="ShortWeight">Complaints with reason ShortWeight.</param>
/// <param name="Other">Complaints with reason Other.</param>
public record ComplaintReportProductDto(
    Guid ProductId,
    string ProductNameBn,
    string ProductNameEn,
    string Unit,
    int Complaints,
    decimal Quantity,
    decimal DeliveredQuantity,
    decimal? ComplaintRatePercent,
    decimal CreditedAmount,
    int BadQuality,
    int Damaged,
    int ShortWeight,
    int Other);

/// <summary>Open and credited complaints about deliveries packed at one hub.</summary>
/// <param name="HubId">The hub, or null for deliveries without a hub.</param>
/// <param name="HubName">The hub's name ("No hub" when null).</param>
/// <param name="Deliveries">Deliveries packed there and handed over in the period.</param>
/// <param name="Complaints">How many complaints.</param>
/// <param name="ComplaintRatePercent">Complaints per 100 deliveries (1 decimal), or null without deliveries in the period.</param>
/// <param name="CreditedAmount">What was given back (BDT).</param>
public record ComplaintReportHubDto(
    Guid? HubId,
    string HubName,
    int Deliveries,
    int Complaints,
    decimal? ComplaintRatePercent,
    decimal CreditedAmount);

/// <summary>One calendar month (Bangladesh time) of the trend.</summary>
/// <param name="Year">The year.</param>
/// <param name="Month">The month, 1–12.</param>
/// <param name="Complaints">Open and credited complaints reported that month.</param>
/// <param name="Rejected">Rejected complaints reported that month.</param>
/// <param name="CreditedAmount">What was given back for them (BDT).</param>
public record ComplaintReportMonthDto(int Year, int Month, int Complaints, int Rejected, decimal CreditedAmount);

/// <summary>Open and credited complaints about products a farmer supplied that week, at that hub.</summary>
/// <param name="FarmerId">The farmer.</param>
/// <param name="FarmerName">The farmer's name.</param>
/// <param name="Village">The farmer's village.</param>
/// <param name="FarmerPhone">The farmer's phone number.</param>
/// <param name="HubName">The hub the farmer brought the produce to.</param>
/// <param name="Complaints">Complaints the farmer may be the source of (one of several farmers, or the only one).</param>
/// <param name="OnlySource">Of those, complaints where the farmer was the only source of the product: certain.</param>
/// <param name="Products">The complained products (English names), alphabetical.</param>
public record ComplaintReportFarmerDto(
    Guid FarmerId,
    string FarmerName,
    string Village,
    string FarmerPhone,
    string HubName,
    int Complaints,
    int OnlySource,
    List<string> Products);
