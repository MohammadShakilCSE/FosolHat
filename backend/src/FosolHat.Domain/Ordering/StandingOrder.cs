using FosolHat.Domain.Common;

namespace FosolHat.Domain.Ordering;

/// <summary>
/// An organization's usual weekly order: the products and quantities it wants every week.
/// When a cycle opens, the standing-order job copies it into a new draft <see cref="Order"/> at that week's prices,
/// which members can still change or cancel. There is at most one standing order per organization.
/// </summary>
public class StandingOrder : Entity
{
    private readonly List<StandingOrderLine> _lines = new();

    // Needed by EF Core to load standing orders from the database.
    private StandingOrder()
    {
    }

    /// <summary>Creates the organization's standing order with the lines of one of its orders.</summary>
    /// <param name="organizationId">The buyer organization it belongs to.</param>
    /// <param name="order">The order to copy: its products and quantities become the weekly template.</param>
    /// <param name="userId">The member who saved it.</param>
    /// <param name="now">The current time (UTC).</param>
    public StandingOrder(Guid organizationId, Order order, Guid userId, DateTimeOffset now)
    {
        OrganizationId = organizationId;
        CreatedAt = now;
        CopyLinesFrom(order, userId, now);
    }

    /// <summary>The buyer organization it belongs to (Identity).</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>True while paused (e.g. the restaurant is closed for a holiday): no orders are created from it.</summary>
    public bool IsPaused { get; private set; }

    /// <summary>The member who last changed it. Orders created from it are recorded as started by this member.</summary>
    public Guid UpdatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<StandingOrderLine> Lines => _lines;

    /// <summary>
    /// Replaces the lines with the products and quantities of this order (one of the organization's orders, any week).
    /// The order must have at least one line.
    /// </summary>
    public void CopyLinesFrom(Order order, Guid userId, DateTimeOffset now)
    {
        if (order.OrganizationId != OrganizationId)
        {
            throw new BusinessRuleException("standing_order.other_organization", "Only your own organization's orders can be copied.");
        }

        if (order.Lines.Count == 0)
        {
            throw new BusinessRuleException("standing_order.no_lines", "This order has no products to repeat.");
        }

        _lines.Clear();
        foreach (var orderLine in order.Lines)
        {
            _lines.Add(new StandingOrderLine(orderLine));
        }

        UpdatedByUserId = userId;
        UpdatedAt = now;
    }

    /// <summary>Stops creating orders from it until <see cref="Resume"/>. Already-created orders are not changed.</summary>
    public void Pause(Guid userId, DateTimeOffset now)
    {
        IsPaused = true;
        UpdatedByUserId = userId;
        UpdatedAt = now;
    }

    /// <summary>Starts creating orders from it again, from the next cycle that has no order yet.</summary>
    public void Resume(Guid userId, DateTimeOffset now)
    {
        IsPaused = false;
        UpdatedByUserId = userId;
        UpdatedAt = now;
    }
}
