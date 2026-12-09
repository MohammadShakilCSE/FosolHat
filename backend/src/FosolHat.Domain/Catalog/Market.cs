namespace FosolHat.Domain.Catalog;

/// <summary>Where produce is sold. Each market has its own price list per cycle.</summary>
public enum Market
{
    /// <summary>Buyers in Dhaka, supplied by truck from the hubs.</summary>
    Dhaka,

    /// <summary>Buyers near a village hub.</summary>
    HubLocal,
}
