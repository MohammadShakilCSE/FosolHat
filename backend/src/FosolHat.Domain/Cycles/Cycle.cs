using FosolHat.Domain.Common;

namespace FosolHat.Domain.Cycles;

/// <summary>
/// One week of one schedule, e.g. "Main, opening Sat 6 Dec 2026". Orders, prices, harvests and deliveries belong to a cycle.
/// Created from a <see cref="CycleSchedule"/> with <see cref="CycleSchedule.CreateCycle"/>. The times are copied,
/// so changing the schedule later does not move a cycle that already exists.
/// </summary>
public class Cycle : Entity
{
    // Needed by EF Core to load cycles from the database.
    private Cycle()
    {
    }

    public Cycle(
        Guid scheduleId,
        DateOnly openDate,
        DateTimeOffset opensAt,
        DateTimeOffset cutoffAt,
        DateOnly harvestDate,
        DateOnly deliveryDate)
    {
        ScheduleId = scheduleId;
        OpenDate = openDate;
        OpensAt = opensAt;
        CutoffAt = cutoffAt;
        HarvestDate = harvestDate;
        DeliveryDate = deliveryDate;
        Status = CycleStatus.Open;
        StatusChangedAt = opensAt;
    }

    public Guid ScheduleId { get; private set; }

    /// <summary>The local (Dhaka) date the cycle opened. With the schedule, it identifies the cycle: one per schedule per open date.</summary>
    public DateOnly OpenDate { get; private set; }

    /// <summary>When ordering opened (UTC).</summary>
    public DateTimeOffset OpensAt { get; private set; }

    /// <summary>Last moment to place or change orders (UTC).</summary>
    public DateTimeOffset CutoffAt { get; private set; }

    public DateOnly HarvestDate { get; private set; }
    public DateOnly DeliveryDate { get; private set; }
    public CycleStatus Status { get; private set; }
    public DateTimeOffset StatusChangedAt { get; private set; }

    /// <summary>True while buyers may still place or change orders.</summary>
    public bool IsAcceptingOrders(DateTimeOffset now)
    {
        return Status == CycleStatus.Open && now < CutoffAt;
    }

    /// <summary>Closes ordering. Only an open cycle can be locked, and only once the cut-off has passed.</summary>
    public void Lock(DateTimeOffset now)
    {
        if (Status != CycleStatus.Open)
        {
            throw new BusinessRuleException("cycle.not_open", $"Only an open cycle can be locked. This one is {Status}.");
        }

        if (now < CutoffAt)
        {
            throw new BusinessRuleException("cycle.cutoff_not_reached", "The cycle cannot be locked before its cut-off time.");
        }

        MoveTo(CycleStatus.Locked, now);
    }

    /// <summary>
    /// Moves to the next status. From Open this is <see cref="Lock"/> (so the cut-off rule applies).
    /// Later modules (Supply, Fulfillment, Money) will call this when their step is done; for now ops do it by hand.
    /// </summary>
    public void Advance(DateTimeOffset now)
    {
        switch (Status)
        {
            case CycleStatus.Open:
                Lock(now);
                break;
            case CycleStatus.Locked:
                MoveTo(CycleStatus.Allocated, now);
                break;
            case CycleStatus.Allocated:
                MoveTo(CycleStatus.Harvesting, now);
                break;
            case CycleStatus.Harvesting:
                MoveTo(CycleStatus.InTransit, now);
                break;
            case CycleStatus.InTransit:
                MoveTo(CycleStatus.Delivered, now);
                break;
            case CycleStatus.Delivered:
                MoveTo(CycleStatus.Settled, now);
                break;
            default:
                throw new BusinessRuleException("cycle.already_settled", "The cycle is settled; it has no next step.");
        }
    }

    private void MoveTo(CycleStatus status, DateTimeOffset now)
    {
        Status = status;
        StatusChangedAt = now;
    }
}
