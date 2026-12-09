namespace FosolHat.Domain.Common;

/// <summary>
/// Where produce is sold. Each market has its own price list per cycle (Catalog), and each buyer organization
/// buys in one market (Identity). Shared by several business areas, so it lives in Common.
/// </summary>
public enum Market
{
    /// <summary>Buyers in Dhaka, supplied by truck from the hubs.</summary>
    Dhaka,

    /// <summary>Buyers near a village hub.</summary>
    HubLocal,
}
