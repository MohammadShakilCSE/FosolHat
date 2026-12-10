using FosolHat.Domain.Common;

namespace FosolHat.Domain.Ordering;

/// <summary>
/// A buyer organization's order for one cycle (week): which products, how much, at this week's prices.
/// Any member changes it freely until the cut-off; then the lock job makes it final (<see cref="Lock"/>).
/// There is at most one order per organization and cycle. Payment is collected on delivery (not handled here yet).
/// </summary>
public class Order : Entity
{
    /// <summary>Largest quantity of one product in one order.</summary>
    public const decimal MaxQuantity = 10_000m;

    private readonly List<OrderLine> _lines = new();

    // Needed by EF Core to load orders from the database.
    private Order()
    {
    }

    /// <param name="cycleId">The cycle (week).</param>
    /// <param name="organizationId">The buyer organization that owns the order.</param>
    /// <param name="createdByUserId">The member who started it.</param>
    /// <param name="market">The organization's market: the order uses this market's prices.</param>
    /// <param name="deliverySlot">When on delivery day it should arrive (the organization's default; buyers can change it).</param>
    /// <param name="cutoffAt">The cycle's cut-off (UTC).</param>
    /// <param name="now">The current time (UTC).</param>
    /// <param name="fromStandingOrder">True when the standing-order job created it from the organization's <see cref="StandingOrder"/>.</param>
    /// <param name="farmBoxId">The box, when the farm-box job created it from the organization's <see cref="FarmBoxSubscription"/>.</param>
    public Order(
        Guid cycleId, Guid organizationId, Guid createdByUserId, Market market, DeliverySlot deliverySlot, DateTimeOffset cutoffAt,
        DateTimeOffset now, bool fromStandingOrder = false, Guid? farmBoxId = null)
    {
        FarmBoxId = farmBoxId;
        DeliverySlot = deliverySlot;
        CycleId = cycleId;
        OrganizationId = organizationId;
        CreatedByUserId = createdByUserId;
        Market = market;
        CutoffAt = cutoffAt;
        FromStandingOrder = fromStandingOrder;
        Status = OrderStatus.Draft;
        CreatedAt = now;
        UpdatedAt = now;
    }

    /// <summary>When on delivery day the buyer wants it: Morning (6–10 am) or Afternoon (2–8 pm).</summary>
    public DeliverySlot DeliverySlot { get; private set; }

    /// <summary>The cycle (week) this order is for. The cycle itself belongs to the Cycles area.</summary>
    public Guid CycleId { get; private set; }

    /// <summary>The buyer organization that owns the order (Identity). Every member sees and changes the same order.</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>The member who started the order (Identity user).</summary>
    public Guid CreatedByUserId { get; private set; }

    /// <summary>
    /// Whose prices the order uses, copied from the organization when the order is created.
    /// If ops change the organization's market during the week, this order keeps its market, so its prices stay consistent.
    /// </summary>
    public Market Market { get; private set; }

    /// <summary>The cycle's cut-off (UTC), copied in when the order was created: the last moment it can change.</summary>
    public DateTimeOffset CutoffAt { get; private set; }

    /// <summary>True when it was filled in automatically from the organization's standing order (members can still change it).</summary>
    public bool FromStandingOrder { get; private set; }

    /// <summary>The farm box it was filled in from, or null (members can still change it).</summary>
    public Guid? FarmBoxId { get; private set; }

    public OrderStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the order or one of its lines last changed (UTC).</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>When it was locked at the cut-off (UTC), or null.</summary>
    public DateTimeOffset? LockedAt { get; private set; }

    /// <summary>When it was cancelled (UTC), or null.</summary>
    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>When the order was put on hold (UTC), or null if it never was.</summary>
    public DateTimeOffset? HeldAt { get; private set; }

    /// <summary>While on hold: the moment it is cancelled if the wallet still doesn't cover it (UTC).</summary>
    public DateTimeOffset? HoldUntil { get; private set; }

    public IReadOnlyList<OrderLine> Lines => _lines;

    /// <summary>What the buyer pays (BDT): the sum of the line totals.</summary>
    public decimal Total => _lines.Sum(line => line.LineTotal);

    /// <summary>
    /// Orders this quantity of the product (replacing the old quantity if it is already in the order).
    /// Setting a line on a cancelled order starts it again as a draft with only this line. Only before the cut-off.
    /// </summary>
    public void SetLine(OrderProduct product, decimal quantity, DateTimeOffset now)
    {
        EnsureCanBeChanged(now);

        if (quantity <= 0 || quantity > MaxQuantity || decimal.Round(quantity, 3) != quantity)
        {
            throw new BusinessRuleException(
                "order_line.invalid_quantity", $"The quantity must be more than 0 and at most {MaxQuantity}, with at most 3 decimal places.");
        }

        if (product.WholeUnitsOnly && decimal.Truncate(quantity) != quantity)
        {
            throw new BusinessRuleException(
                "order_line.whole_units_only", "This product is sold by the piece or dozen: order a whole number.");
        }

        // The buyer changed their mind after cancelling: they start again from an empty order,
        // so the products they had cancelled don't come back without them noticing.
        if (Status == OrderStatus.Cancelled)
        {
            _lines.Clear();
            Status = OrderStatus.Draft;
            CancelledAt = null;
        }

        var existingLine = _lines.Find(line => line.ProductId == product.ProductId);
        if (existingLine == null)
        {
            _lines.Add(new OrderLine(product, quantity));
        }
        else
        {
            existingLine.Change(product, quantity);
        }

        UpdatedAt = now;
    }

    /// <summary>Takes the product out of the order. Does nothing if it isn't in it. Only before the cut-off.</summary>
    public void RemoveLine(Guid productId, DateTimeOffset now)
    {
        EnsureCanBeChanged(now);

        var existingLine = _lines.Find(line => line.ProductId == productId);
        if (existingLine != null)
        {
            _lines.Remove(existingLine);
        }

        UpdatedAt = now;
    }

    /// <summary>
    /// The buyer doesn't want anything this week. The lines are kept so ops can see what was cancelled;
    /// setting a line again starts a new, empty draft.
    /// </summary>
    /// <summary>Changes when on delivery day the order should arrive. Like the lines, only until the cut-off.</summary>
    public void ChangeDeliverySlot(DeliverySlot deliverySlot, DateTimeOffset now)
    {
        EnsureCanBeChanged(now);

        DeliverySlot = deliverySlot;
        UpdatedAt = now;
    }

    public void Cancel(DateTimeOffset now)
    {
        EnsureCanBeChanged(now);

        Status = OrderStatus.Cancelled;
        CancelledAt = now;
        UpdatedAt = now;
    }

    /// <summary>
    /// Makes the order final at the cut-off (called by the lock job). An order with no lines is cancelled instead,
    /// because there is nothing to deliver.
    /// </summary>
    public void Lock(DateTimeOffset now)
    {
        if (Status != OrderStatus.Draft)
        {
            throw new BusinessRuleException("order.not_draft", "Only a draft order can be locked.");
        }

        if (now < CutoffAt)
        {
            throw new BusinessRuleException("order.before_cutoff", "An order can only be locked after the cycle's cut-off.");
        }

        if (_lines.Count == 0)
        {
            Status = OrderStatus.Cancelled;
            CancelledAt = now;
        }
        else
        {
            Status = OrderStatus.Locked;
            LockedAt = now;
        }

        UpdatedAt = now;
    }

    /// <summary>
    /// At the cut-off, instead of <see cref="Lock"/>: a prepaid buyer's wallet doesn't cover the order, so it waits
    /// for payment until <paramref name="holdUntil"/> (called by the lock job).
    /// </summary>
    public void Hold(DateTimeOffset now, DateTimeOffset holdUntil)
    {
        if (Status != OrderStatus.Draft)
        {
            throw new BusinessRuleException("order.not_draft", "Only a draft order can be put on hold.");
        }

        if (now < CutoffAt)
        {
            throw new BusinessRuleException("order.before_cutoff", "An order can only be put on hold after the cycle's cut-off.");
        }

        if (_lines.Count == 0)
        {
            throw new BusinessRuleException("order.empty", "An empty order can't be put on hold.");
        }

        if (holdUntil <= now)
        {
            throw new BusinessRuleException("order.invalid_hold", "The hold must end in the future.");
        }

        Status = OrderStatus.OnHold;
        HeldAt = now;
        HoldUntil = holdUntil;
        UpdatedAt = now;
    }

    /// <summary>The wallet now covers the held order, or ops release it: it becomes final (Locked) and is delivered.</summary>
    public void Release(DateTimeOffset now)
    {
        EnsureOnHold();

        Status = OrderStatus.Locked;
        LockedAt = now;
        UpdatedAt = now;
    }

    /// <summary>The hold time ran out without payment, or ops cancel it: nothing is delivered.</summary>
    public void CancelHold(DateTimeOffset now)
    {
        EnsureOnHold();

        Status = OrderStatus.Cancelled;
        CancelledAt = now;
        UpdatedAt = now;
    }

    private void EnsureOnHold()
    {
        if (Status != OrderStatus.OnHold)
        {
            throw new BusinessRuleException("order.not_on_hold", "This order is not on hold.");
        }
    }

    private void EnsureCanBeChanged(DateTimeOffset now)
    {
        if (Status == OrderStatus.Locked)
        {
            throw new BusinessRuleException("order.locked", "This order is locked; it can no longer change.");
        }

        if (now >= CutoffAt)
        {
            throw new BusinessRuleException("order.cutoff_passed", "The cut-off for this week has passed; the order can no longer change.");
        }
    }
}
