namespace FosolHat.Domain.Cycles;

/// <summary>
/// Where a weekly cycle is. It only moves forward, one step at a time (see <see cref="Cycle.Advance"/>):
/// Open → Locked → Allocated → Harvesting → InTransit → Delivered → Settled.
/// </summary>
public enum CycleStatus
{
    /// <summary>Buyers can place and edit orders until the cut-off.</summary>
    Open,

    /// <summary>Cut-off passed: orders are final.</summary>
    Locked,

    /// <summary>Demand is split among farmers and confirmed.</summary>
    Allocated,

    /// <summary>Farmers are harvesting; hubs weigh, grade and pack.</summary>
    Harvesting,

    /// <summary>The truck has left for Dhaka.</summary>
    InTransit,

    /// <summary>All deliveries are closed.</summary>
    Delivered,

    /// <summary>Complaint window over, farmers paid, invoices sent. Final.</summary>
    Settled,
}
