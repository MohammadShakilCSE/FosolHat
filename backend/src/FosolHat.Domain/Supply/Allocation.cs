using FosolHat.Domain.Common;

namespace FosolHat.Domain.Supply;

/// <summary>
/// How much of one product one farmer supplies in one cycle (week), at that week's farmer price.
/// On harvest day the hub agent weighs and grades what the farmer brings: each weighing is a <see cref="HarvestLog"/>.
/// At most one allocation per cycle, farmer and product.
/// </summary>
public class Allocation : Entity
{
    /// <summary>Largest quantity of one product for one farmer in one week.</summary>
    public const decimal MaxQuantity = 100_000m;

    private readonly List<HarvestLog> _harvestLogs = new();

    // Needed by EF Core to load allocations from the database.
    private Allocation()
    {
        ProductNameBn = "";
        ProductNameEn = "";
        Unit = "";
    }

    /// <param name="cycleId">The cycle (week).</param>
    /// <param name="hubId">The farmer's hub, where the harvest is brought.</param>
    /// <param name="farmerId">The farmer.</param>
    /// <param name="product">The product with this week's farmer price.</param>
    /// <param name="quantity">How many units the farmer is asked to supply.</param>
    /// <param name="createdByUserId">The ops user who planned it.</param>
    /// <param name="now">The current time (UTC).</param>
    public Allocation(
        Guid cycleId, Guid hubId, Guid farmerId, AllocationProduct product, decimal quantity, Guid createdByUserId, DateTimeOffset now)
    {
        CheckQuantity(quantity, product.WholeUnitsOnly, "allocation");

        CycleId = cycleId;
        HubId = hubId;
        FarmerId = farmerId;
        ProductId = product.ProductId;
        ProductNameBn = product.NameBn;
        ProductNameEn = product.NameEn;
        Unit = product.Unit;
        FarmerPrice = product.FarmerPrice;
        GradeAPremiumPercent = product.GradeAPremiumPercent;
        Quantity = quantity;
        CreatedByUserId = createdByUserId;
        CreatedAt = now;
        UpdatedAt = now;
    }

    /// <summary>The cycle (week). It belongs to the Cycles area.</summary>
    public Guid CycleId { get; private set; }

    /// <summary>The hub the harvest is brought to (the farmer's hub when it was planned).</summary>
    public Guid HubId { get; private set; }

    public Guid FarmerId { get; private set; }

    /// <summary>The product (Catalog). Its names and unit are copied in, like on an order line.</summary>
    public Guid ProductId { get; private set; }

    public string ProductNameBn { get; private set; }
    public string ProductNameEn { get; private set; }

    /// <summary>"Kg", "Piece" or "Dozen".</summary>
    public string Unit { get; private set; }

    /// <summary>How many units the farmer is asked to supply.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>The farmer price per unit for grade B (BDT), from the week's published price list. It never changes.</summary>
    public decimal FarmerPrice { get; private set; }

    /// <summary>Extra paid for grade A, in percent of the farmer price.</summary>
    public decimal GradeAPremiumPercent { get; private set; }

    public Guid CreatedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the quantity changed or a harvest was logged (UTC).</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Every weighing, including ones that were later corrected (see <see cref="HarvestLog.ReplacesHarvestLogId"/>).</summary>
    public IReadOnlyList<HarvestLog> HarvestLogs => _harvestLogs;

    /// <summary>The weighings that count: every log that no later log replaces.</summary>
    public IEnumerable<HarvestLog> CurrentHarvestLogs =>
        _harvestLogs.Where(log => !_harvestLogs.Any(other => other.ReplacesHarvestLogId == log.Id));

    /// <summary>Units harvested in this grade, counting only <see cref="CurrentHarvestLogs"/>.</summary>
    public decimal HarvestedQuantity(HarvestGrade grade)
    {
        return CurrentHarvestLogs.Where(log => log.Grade == grade).Sum(log => log.Quantity);
    }

    /// <summary>
    /// What the farmer earns (BDT): grade A at the farmer price plus the premium, grade B at the farmer price.
    /// Rejected produce is not paid.
    /// </summary>
    public decimal FarmerAmount
    {
        get
        {
            var gradeAPrice = FarmerPrice * (1 + GradeAPremiumPercent / 100);
            var gradeA = decimal.Round(HarvestedQuantity(HarvestGrade.A) * gradeAPrice, 2, MidpointRounding.AwayFromZero);
            var gradeB = decimal.Round(HarvestedQuantity(HarvestGrade.B) * FarmerPrice, 2, MidpointRounding.AwayFromZero);
            return gradeA + gradeB;
        }
    }

    /// <summary>Changes how much the farmer is asked to supply. Harvests already logged stay.</summary>
    public void ChangeQuantity(decimal quantity, DateTimeOffset now)
    {
        CheckQuantity(quantity, Unit != "Kg", "allocation");

        Quantity = quantity;
        UpdatedAt = now;
    }

    /// <summary>
    /// Records one weighing. Logs are never changed or deleted: to correct one, log again with
    /// <paramref name="replacesHarvestLogId"/>, and the old one stops counting.
    /// Logging the same <paramref name="harvestLogId"/> twice does nothing (the field app may resend after a bad connection).
    /// </summary>
    /// <param name="harvestLogId">The id, created by the field app.</param>
    /// <param name="quantity">Units weighed or counted.</param>
    /// <param name="grade">A, B or Reject.</param>
    /// <param name="replacesHarvestLogId">The earlier log of this allocation that this one corrects, or null.</param>
    /// <param name="note">Optional note, e.g. "wet from rain".</param>
    /// <param name="loggedByUserId">The hub agent.</param>
    /// <param name="now">The current time (UTC).</param>
    public void LogHarvest(
        Guid harvestLogId, decimal quantity, HarvestGrade grade, Guid? replacesHarvestLogId, string? note, Guid loggedByUserId, DateTimeOffset now)
    {
        if (_harvestLogs.Exists(log => log.Id == harvestLogId))
        {
            return;
        }

        CheckQuantity(quantity, Unit != "Kg", "harvest_log");

        if (replacesHarvestLogId != null)
        {
            if (!_harvestLogs.Exists(log => log.Id == replacesHarvestLogId))
            {
                throw new BusinessRuleException("harvest_log.not_found", "The log to correct isn't part of this allocation.");
            }

            if (_harvestLogs.Exists(log => log.ReplacesHarvestLogId == replacesHarvestLogId))
            {
                throw new BusinessRuleException("harvest_log.already_replaced", "This log was already corrected. Correct the newer one instead.");
            }
        }

        _harvestLogs.Add(new HarvestLog(harvestLogId, quantity, grade, replacesHarvestLogId, note, loggedByUserId, now));
        UpdatedAt = now;
    }

    /// <summary>
    /// Throws unless a photo can be added to this log: it must be one of this allocation's logs
    /// (<c>harvest_log.not_found</c>) and not corrected by a newer one (<c>harvest_log.already_replaced</c>).
    /// Called before the file is saved, so a refused photo leaves no file behind.
    /// </summary>
    public void EnsureCanAddHarvestPhoto(Guid harvestLogId)
    {
        if (!_harvestLogs.Exists(log => log.Id == harvestLogId))
        {
            throw new BusinessRuleException("harvest_log.not_found", "This weighing isn't part of this allocation.");
        }

        if (_harvestLogs.Exists(log => log.ReplacesHarvestLogId == harvestLogId))
        {
            throw new BusinessRuleException("harvest_log.already_replaced", "This weighing was corrected. Add the photo to the newer one.");
        }
    }

    /// <summary>Keeps (or replaces) the photo of a weighing's produce. Returns the previous file name, or null.</summary>
    public string? SetHarvestPhoto(Guid harvestLogId, string fileName, DateTimeOffset now)
    {
        EnsureCanAddHarvestPhoto(harvestLogId);

        var log = _harvestLogs.Find(l => l.Id == harvestLogId)!;
        var previousFileName = log.SetPhoto(fileName);
        UpdatedAt = now;
        return previousFileName;
    }

    // The same rules for planned and harvested quantities; only the error code prefix differs.
    // Internal: FarmerCrop uses the same rules for its weekly quantity.
    internal static void CheckQuantity(decimal quantity, bool wholeUnitsOnly, string codePrefix)
    {
        if (quantity <= 0 || quantity > MaxQuantity || decimal.Round(quantity, 3) != quantity)
        {
            throw new BusinessRuleException(
                codePrefix + ".invalid_quantity", $"The quantity must be more than 0 and at most {MaxQuantity}, with at most 3 decimal places.");
        }

        if (wholeUnitsOnly && decimal.Truncate(quantity) != quantity)
        {
            throw new BusinessRuleException(codePrefix + ".whole_units_only", "This product is counted by the piece or dozen: use a whole number.");
        }
    }
}
