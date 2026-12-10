namespace FosolHat.Domain.Money;

/// <summary>Where an online top-up is. Only <see cref="Pending"/> can change; the others are final.</summary>
public enum OnlineTopUpStatus
{
    /// <summary>The buyer was sent to bKash or Nagad and hasn't finished, or we haven't checked the result yet.</summary>
    Pending,

    /// <summary>Paid: the money is in the wallet.</summary>
    Completed,

    /// <summary>The buyer cancelled on the provider's page.</summary>
    Cancelled,

    /// <summary>The provider refused the payment, or the buyer never finished it (expired).</summary>
    Failed,
}
