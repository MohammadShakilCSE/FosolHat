namespace FosolHat.Domain.Notifications;

/// <summary>Which message it is. The text itself is written when the message is queued.</summary>
public enum NotificationTemplate
{
    /// <summary>To the buyer: the driver has picked up the order.</summary>
    DeliveryOnTheWay,

    /// <summary>To the buyer: the order was handed over, with what they pay.</summary>
    DeliveryCompleted,

    /// <summary>To a farmer: what to bring to the hub this week.</summary>
    FarmerAllocation,

    /// <summary>To the buyer: their complaint was credited or rejected.</summary>
    ComplaintResolved,

    /// <summary>To the buyer: their order is on hold until they add money to the wallet.</summary>
    OrderOnHold,
}
