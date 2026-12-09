namespace FosolHat.Domain.Ordering;

/// <summary>Where an order is in its life.</summary>
public enum OrderStatus
{
    /// <summary>The buyer can still change it, until the cycle's cut-off.</summary>
    Draft,

    /// <summary>Past the cut-off: final, nothing can change. Prices and total are fixed.</summary>
    Locked,

    /// <summary>The buyer cancelled it before the cut-off, or it was still empty at the cut-off.</summary>
    Cancelled,
}
