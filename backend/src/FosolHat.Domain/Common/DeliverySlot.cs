namespace FosolHat.Domain.Common;

/// <summary>
/// When on delivery day an order reaches the buyer (Bangladesh time). Chosen on the order (Ordering) and copied to the
/// delivery (Fulfillment), so it lives in Common.
/// </summary>
public enum DeliverySlot
{
    /// <summary>6–10 am: restaurants and shops get their produce before they open. The default for businesses.</summary>
    Morning,

    /// <summary>2–8 pm: households, when someone is at home. The default for households.</summary>
    Afternoon,
}
