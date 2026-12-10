namespace FosolHat.Domain.Fulfillment;

/// <summary>Where a truck run from a hub to Dhaka is.</summary>
public enum ShipmentStatus
{
    /// <summary>Created; packed deliveries are being loaded onto the truck at the hub.</summary>
    Loading,

    /// <summary>The truck has left the hub.</summary>
    InTransit,

    /// <summary>The truck reached the Dhaka depot: drivers can pick up its deliveries.</summary>
    Arrived,
}
