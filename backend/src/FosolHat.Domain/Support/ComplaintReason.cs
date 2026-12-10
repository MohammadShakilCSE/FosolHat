namespace FosolHat.Domain.Support;

/// <summary>What was wrong with the product.</summary>
public enum ComplaintReason
{
    /// <summary>Not fresh, rotten, or not the quality ordered.</summary>
    BadQuality,

    /// <summary>Crushed or broken on the way.</summary>
    Damaged,

    /// <summary>Less than the delivery note says.</summary>
    ShortWeight,

    /// <summary>Anything else: the description says what.</summary>
    Other,
}
