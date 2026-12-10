namespace FosolHat.Domain.Notifications;

/// <summary>Which message it is. The text itself is written when the message is queued.</summary>
public enum NotificationTemplate
{
    /// <summary>To the buyer: the truck with their order left the hub for Dhaka.</summary>
    TruckLeft,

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

    /// <summary>To a buyer on credit: their weekly invoice, with the amount and the last day to pay.</summary>
    InvoiceIssued,

    /// <summary>To a buyer on credit: an invoice is due tomorrow and still not paid (sent once).</summary>
    InvoiceDueTomorrow,

    /// <summary>To a buyer on credit: an invoice is past its due date (sent once).</summary>
    InvoiceOverdue,

    /// <summary>To the buyer: their draft order becomes final soon (and, for prepaid buyers, what to add to the wallet).</summary>
    CutoffReminder,

    /// <summary>To the buyer: their order is final (locked), with the total.</summary>
    OrderConfirmed,

    /// <summary>To the buyer: money came into their wallet, with the new balance.</summary>
    PaymentReceived,

    /// <summary>To the buyer: their held order is cancelled within the hour unless they pay.</summary>
    HoldEnding,
}
