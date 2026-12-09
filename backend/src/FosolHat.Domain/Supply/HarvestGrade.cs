namespace FosolHat.Domain.Supply;

/// <summary>The quality of harvested produce, decided by the hub agent when weighing.</summary>
public enum HarvestGrade
{
    /// <summary>Top quality: the farmer gets the price list's grade A premium on top of the farmer price.</summary>
    A,

    /// <summary>Normal quality: the farmer price.</summary>
    B,

    /// <summary>Not good enough to sell: not paid, not delivered.</summary>
    Reject,
}
