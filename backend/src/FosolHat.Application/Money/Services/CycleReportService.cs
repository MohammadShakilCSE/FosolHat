using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Services;

public class CycleReportService : ICycleReportService
{
    private readonly ICycleLookup _cycleLookup;
    private readonly IOrderLookup _orderLookup;
    private readonly IDeliveryLookup _deliveryLookup;
    private readonly IFarmerEarningsLookup _farmerEarningsLookup;
    private readonly IPayoutBatchRepository _payoutBatchRepository;
    private readonly ILedgerRepository _ledgerRepository;

    public CycleReportService(
        ICycleLookup cycleLookup,
        IOrderLookup orderLookup,
        IDeliveryLookup deliveryLookup,
        IFarmerEarningsLookup farmerEarningsLookup,
        IPayoutBatchRepository payoutBatchRepository,
        ILedgerRepository ledgerRepository)
    {
        _cycleLookup = cycleLookup;
        _orderLookup = orderLookup;
        _deliveryLookup = deliveryLookup;
        _farmerEarningsLookup = farmerEarningsLookup;
        _payoutBatchRepository = payoutBatchRepository;
        _ledgerRepository = ledgerRepository;
    }

    public async Task<CycleReportDto> GetAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var cycle = await _cycleLookup.GetAsync(cycleId, cancellationToken);
        if (cycle == null)
        {
            throw new NotFoundException("cycle.not_found", "There is no cycle with this id.");
        }

        var demand = await _orderLookup.GetDemandAsync(cycleId, cancellationToken);
        var deliveries = await _deliveryLookup.ListDeliveredForCycleAsync(cycleId, cancellationToken);
        var purchases = await _farmerEarningsLookup.ListPurchasesByProductAsync(cycleId, cancellationToken);
        var batch = await _payoutBatchRepository.FindForCycleAsync(cycleId, cancellationToken);

        var products = BuildProductRows(demand, deliveries, purchases);

        // Sales come from what was delivered; the ledger says which of those deliveries were already charged.
        var deliveryIds = deliveries.Select(d => d.DeliveryId).ToList();
        var chargedIds = await _ledgerRepository.ListExistingReferencesAsync(JournalType.DeliveryCharge, deliveryIds, cancellationToken);
        var salesCharged = deliveries.Where(d => chargedIds.Contains(d.DeliveryId)).Sum(DeliveryTotal);

        var sales = products.Sum(p => p.Sales);
        var farmerPurchases = products.Sum(p => p.FarmerPurchases);
        var grossMargin = sales - farmerPurchases;
        decimal? grossMarginPercent = null;
        if (sales > 0)
        {
            grossMarginPercent = decimal.Round(grossMargin / sales * 100, 1, MidpointRounding.AwayFromZero);
        }

        var summary = new CycleReportSummaryDto(
            deliveries.Count,
            sales,
            salesCharged,
            farmerPurchases,
            batch?.Status,
            batch != null && batch.Status == PayoutBatchStatus.Paid ? batch.Total : 0,
            grossMargin,
            grossMarginPercent);

        return new CycleReportDto(cycle.Id, cycle.ScheduleName, cycle.OpenDate, summary, products);
    }

    /// <summary>One row per product found in the orders, the deliveries or the harvest, largest sales first.</summary>
    private static List<CycleReportProductDto> BuildProductRows(
        List<ProductDemandInfo> demand, List<DeliveredOrderDetailsInfo> deliveries, List<ProductPurchaseInfo> purchases)
    {
        var deliveredLines = deliveries.SelectMany(d => d.Lines).ToList();

        // Every product that appears anywhere, with its names and unit from the first place it appears.
        var products = new Dictionary<Guid, (string NameEn, string NameBn, string Unit)>();
        foreach (var item in demand)
        {
            products.TryAdd(item.ProductId, (item.NameEn, item.NameBn, item.Unit));
        }
        foreach (var line in deliveredLines)
        {
            products.TryAdd(line.ProductId, (line.ProductNameEn, line.ProductNameBn, line.Unit));
        }
        foreach (var purchase in purchases)
        {
            products.TryAdd(purchase.ProductId, (purchase.NameEn, purchase.NameBn, purchase.Unit));
        }

        var rows = new List<CycleReportProductDto>();
        foreach (var (productId, product) in products)
        {
            var lines = deliveredLines.Where(l => l.ProductId == productId).ToList();
            var purchase = purchases.Find(p => p.ProductId == productId);

            var sales = lines.Sum(LineTotal);
            var farmerPurchases = purchase == null ? 0 : purchase.Amount;

            rows.Add(new CycleReportProductDto(
                productId,
                product.NameEn,
                product.NameBn,
                product.Unit,
                demand.Where(d => d.ProductId == productId).Sum(d => d.Quantity),
                lines.Sum(l => l.AcceptedQuantity),
                sales,
                purchase == null ? 0 : purchase.GradeAQuantity + purchase.GradeBQuantity,
                purchase == null ? 0 : purchase.RejectedQuantity,
                farmerPurchases,
                sales - farmerPurchases));
        }

        return rows.OrderByDescending(r => r.Sales).ThenBy(r => r.NameEn).ToList();
    }

    // Rounded per line, like the delivered total that is charged to the wallet.
    private static decimal LineTotal(DeliveredLineInfo line)
    {
        return decimal.Round(line.AcceptedQuantity * line.UnitPrice, 2, MidpointRounding.AwayFromZero);
    }

    private static decimal DeliveryTotal(DeliveredOrderDetailsInfo delivery)
    {
        return delivery.Lines.Sum(LineTotal);
    }
}
