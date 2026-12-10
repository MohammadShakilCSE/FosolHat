namespace FosolHat.Domain.Support;

/// <summary>Open until ops decide: credited (money back to the wallet) or rejected.</summary>
public enum ComplaintStatus
{
    Open,
    Credited,
    Rejected,
}
