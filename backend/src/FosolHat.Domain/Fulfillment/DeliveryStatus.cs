namespace FosolHat.Domain.Fulfillment;

/// <summary>Where a delivery is, from packing at the hub to the buyer's door.</summary>
public enum DeliveryStatus
{
    /// <summary>Created from a locked order; the hub agent is putting it in crates.</summary>
    Pending,

    /// <summary>All crates are packed and labelled; waiting for the driver.</summary>
    Packed,

    /// <summary>The driver has picked it up and is on the way.</summary>
    OutForDelivery,

    /// <summary>Handed over: the buyer's accepted quantities are recorded.</summary>
    Delivered,
}
