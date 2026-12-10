namespace FosolHat.Domain.Ordering;

/// <summary>Where an order is in its life.</summary>
public enum OrderStatus
{
    /// <summary>The buyer can still change it, until the cycle's cut-off.</summary>
    Draft,

    /// <summary>Past the cut-off: final, nothing can change. Prices and total are fixed.</summary>
    Locked,

    /// <summary>The buyer cancelled it before the cut-off, it was still empty at the cut-off, or it stayed on hold too long.</summary>
    Cancelled,

    /// <summary>
    /// Past the cut-off, but a prepaid buyer's wallet doesn't cover it. Nothing can change; it becomes Locked when the
    /// wallet covers it (or ops release it), and Cancelled when the hold time runs out.
    /// </summary>
    OnHold,
}
