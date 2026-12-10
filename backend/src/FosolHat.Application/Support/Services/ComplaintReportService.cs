using FosolHat.Application.Common;
using FosolHat.Application.Support.Dtos;
using FosolHat.Application.Support.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Support;

namespace FosolHat.Application.Support.Services;

public class ComplaintReportService : IComplaintReportService
{
    /// <summary>The period shown when no dates are given.</summary>
    public const int DefaultDays = 30;

    /// <summary>The longest period, so one report doesn't read years of complaints.</summary>
    public const int MaxDays = 366;

    /// <summary>How many calendar months the trend shows.</summary>
    public const int TrendMonths = 6;

    private readonly IComplaintRepository _complaintRepository;
    private readonly IDeliveryLookup _deliveryLookup;
    private readonly IHarvestSourceLookup _harvestSourceLookup;
    private readonly IHubLookup _hubLookup;
    private readonly TimeProvider _timeProvider;

    public ComplaintReportService(
        IComplaintRepository complaintRepository,
        IDeliveryLookup deliveryLookup,
        IHarvestSourceLookup harvestSourceLookup,
        IHubLookup hubLookup,
        TimeProvider timeProvider)
    {
        _complaintRepository = complaintRepository;
        _deliveryLookup = deliveryLookup;
        _harvestSourceLookup = harvestSourceLookup;
        _hubLookup = hubLookup;
        _timeProvider = timeProvider;
    }

    public async Task<ComplaintReportDto> GetAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var lastDay = to ?? BangladeshTime.LocalDate(_timeProvider.GetUtcNow());
        var firstDay = from ?? lastDay.AddDays(-(DefaultDays - 1));
        if (firstDay > lastDay || lastDay.DayNumber - firstDay.DayNumber + 1 > MaxDays)
        {
            throw new BadRequestException("report.invalid_period", $"Choose a period of 1 to {MaxDays} days, the first day before the last.");
        }

        var periodStart = BangladeshTime.ToUtc(firstDay, TimeOnly.MinValue);
        var periodEnd = BangladeshTime.ToUtc(lastDay.AddDays(1), TimeOnly.MinValue);
        var complaints = await _complaintRepository.ListCreatedBetweenAsync(periodStart, periodEnd, cancellationToken);
        // What was delivered in the same period, to turn complaint counts into rates.
        var delivered = await _deliveryLookup.ListDeliveredBetweenAsync(periodStart, periodEnd, cancellationToken);

        // Rejected complaints were judged unfounded: they are in the totals but not held against anyone.
        var counted = complaints.Where(c => c.Status != ComplaintStatus.Rejected).ToList();

        var deliveryIds = counted.Select(c => c.DeliveryId).Distinct().ToList();
        var places = await _deliveryLookup.ListPlacesAsync(deliveryIds, cancellationToken);
        var hubs = await _hubLookup.ListAsync(cancellationToken);

        var farmers = await BuildFarmerRowsAsync(counted, places, hubs, cancellationToken);
        var withoutKnownFarmer = counted.Count - farmers.TracedComplaintIds.Count;

        var summary = new ComplaintReportSummaryDto(
            complaints.Count,
            complaints.Count(c => c.Status == ComplaintStatus.Open),
            complaints.Count(c => c.Status == ComplaintStatus.Credited),
            complaints.Count(c => c.Status == ComplaintStatus.Rejected),
            complaints.Sum(c => c.ClaimedAmount),
            complaints.Sum(c => c.CreditAmount ?? 0),
            withoutKnownFarmer);

        var months = await BuildMonthRowsAsync(lastDay, cancellationToken);

        return new ComplaintReportDto(
            firstDay,
            lastDay,
            summary,
            BuildProductRows(counted, delivered),
            BuildHubRows(counted, places, hubs, delivered),
            farmers.Rows,
            months);
    }

    // part / whole as a percentage with 1 decimal, or null when there is nothing to compare with.
    private static decimal? Percent(decimal part, decimal whole)
    {
        if (whole == 0)
        {
            return null;
        }

        return decimal.Round(part / whole * 100, 1, MidpointRounding.AwayFromZero);
    }

    private static List<ComplaintReportProductDto> BuildProductRows(List<Complaint> counted, List<DeliveredAtHubInfo> delivered)
    {
        var rows = new List<ComplaintReportProductDto>();
        foreach (var product in counted.GroupBy(c => c.ProductId))
        {
            var first = product.First();
            var complainedQuantity = product.Sum(c => c.Quantity);
            var deliveredQuantity = delivered
                .SelectMany(d => d.Lines)
                .Where(line => line.ProductId == product.Key)
                .Sum(line => line.AcceptedQuantity);

            rows.Add(new ComplaintReportProductDto(
                product.Key,
                first.ProductNameBn,
                first.ProductNameEn,
                first.Unit,
                product.Count(),
                complainedQuantity,
                deliveredQuantity,
                Percent(complainedQuantity, deliveredQuantity),
                product.Sum(c => c.CreditAmount ?? 0),
                product.Count(c => c.Reason == ComplaintReason.BadQuality),
                product.Count(c => c.Reason == ComplaintReason.Damaged),
                product.Count(c => c.Reason == ComplaintReason.ShortWeight),
                product.Count(c => c.Reason == ComplaintReason.Other)));
        }

        return rows.OrderByDescending(r => r.Complaints).ThenBy(r => r.ProductNameEn).ToList();
    }

    private static List<ComplaintReportHubDto> BuildHubRows(
        List<Complaint> counted, List<DeliveryPlaceInfo> places, List<HubInfo> hubs, List<DeliveredAtHubInfo> delivered)
    {
        // Every hub with complaints or deliveries in the period: a hub with many deliveries and no complaints is good news.
        var hubIds = counted
            .Select(c => places.Find(p => p.DeliveryId == c.DeliveryId)?.HubId)
            .Concat(delivered.Select(d => d.HubId))
            .Distinct()
            .ToList();

        var rows = new List<ComplaintReportHubDto>();
        foreach (var hubId in hubIds)
        {
            var hubName = "No hub";
            if (hubId != null)
            {
                hubName = hubs.Find(h => h.Id == hubId)?.Name ?? "Unknown hub";
            }

            var hubComplaints = counted.Where(c => places.Find(p => p.DeliveryId == c.DeliveryId)?.HubId == hubId).ToList();
            var deliveries = delivered.Count(d => d.HubId == hubId);
            rows.Add(new ComplaintReportHubDto(
                hubId,
                hubName,
                deliveries,
                hubComplaints.Count,
                Percent(hubComplaints.Count, deliveries),
                hubComplaints.Sum(c => c.CreditAmount ?? 0)));
        }

        return rows
            .OrderByDescending(r => r.ComplaintRatePercent ?? 0)
            .ThenByDescending(r => r.Complaints)
            .ThenBy(r => r.HubName)
            .ToList();
    }

    // The last TrendMonths calendar months (Bangladesh time) up to the month of lastDay, oldest first.
    private async Task<List<ComplaintReportMonthDto>> BuildMonthRowsAsync(DateOnly lastDay, CancellationToken cancellationToken)
    {
        var firstMonth = new DateOnly(lastDay.Year, lastDay.Month, 1).AddMonths(-(TrendMonths - 1));
        var afterLastMonth = new DateOnly(lastDay.Year, lastDay.Month, 1).AddMonths(1);
        var complaints = await _complaintRepository.ListCreatedBetweenAsync(
            BangladeshTime.ToUtc(firstMonth, TimeOnly.MinValue),
            BangladeshTime.ToUtc(afterLastMonth, TimeOnly.MinValue),
            cancellationToken);

        var rows = new List<ComplaintReportMonthDto>();
        for (var month = firstMonth; month < afterLastMonth; month = month.AddMonths(1))
        {
            var inMonth = complaints
                .Where(c =>
                {
                    var reported = BangladeshTime.LocalDate(c.CreatedAt);
                    return reported.Year == month.Year && reported.Month == month.Month;
                })
                .ToList();

            rows.Add(new ComplaintReportMonthDto(
                month.Year,
                month.Month,
                inMonth.Count(c => c.Status != ComplaintStatus.Rejected),
                inMonth.Count(c => c.Status == ComplaintStatus.Rejected),
                inMonth.Sum(c => c.CreditAmount ?? 0)));
        }

        return rows;
    }

    // The farmer rows, and which complaints could be traced to at least one farmer.
    private record FarmerRows(List<ComplaintReportFarmerDto> Rows, HashSet<Guid> TracedComplaintIds);

    // Collects one farmer's numbers while going through the complaints.
    private class FarmerTally
    {
        public required HarvestSourceInfo Farmer { get; init; }
        public required string HubName { get; init; }
        public int Complaints { get; set; }
        public int OnlySource { get; set; }
        public SortedSet<string> Products { get; } = [];
    }

    private async Task<FarmerRows> BuildFarmerRowsAsync(
        List<Complaint> counted, List<DeliveryPlaceInfo> places, List<HubInfo> hubs, CancellationToken cancellationToken)
    {
        var tallies = new Dictionary<Guid, FarmerTally>();
        var traced = new HashSet<Guid>();

        // Harvest is looked up once per week and hub, for all the complained products of that week and hub.
        var withPlace = counted
            .Select(complaint => new { Complaint = complaint, Place = places.Find(p => p.DeliveryId == complaint.DeliveryId) })
            .Where(x => x.Place != null && x.Place.HubId != null)
            .ToList();

        foreach (var weekAndHub in withPlace.GroupBy(x => new { x.Place!.CycleId, HubId = x.Place.HubId!.Value }))
        {
            var productIds = weekAndHub.Select(x => x.Complaint.ProductId).Distinct().ToList();
            var sources = await _harvestSourceLookup.ListSourcesAsync(
                weekAndHub.Key.CycleId, weekAndHub.Key.HubId, productIds, cancellationToken);
            var hubName = hubs.Find(h => h.Id == weekAndHub.Key.HubId)?.Name ?? "Unknown hub";

            foreach (var item in weekAndHub)
            {
                var farmersOfProduct = sources.Where(s => s.ProductId == item.Complaint.ProductId).ToList();
                if (farmersOfProduct.Count > 0)
                {
                    traced.Add(item.Complaint.Id);
                }

                foreach (var source in farmersOfProduct)
                {
                    if (!tallies.TryGetValue(source.FarmerId, out var tally))
                    {
                        tally = new FarmerTally { Farmer = source, HubName = hubName };
                        tallies[source.FarmerId] = tally;
                    }

                    tally.Complaints++;
                    if (farmersOfProduct.Count == 1)
                    {
                        tally.OnlySource++;
                    }
                    tally.Products.Add(item.Complaint.ProductNameEn);
                }
            }
        }

        var rows = tallies.Values
            .Select(t => new ComplaintReportFarmerDto(
                t.Farmer.FarmerId, t.Farmer.FarmerName, t.Farmer.Village, t.Farmer.FarmerPhone, t.HubName,
                t.Complaints, t.OnlySource, t.Products.ToList()))
            .OrderByDescending(r => r.OnlySource)
            .ThenByDescending(r => r.Complaints)
            .ThenBy(r => r.FarmerName)
            .ToList();

        return new FarmerRows(rows, traced);
    }
}
