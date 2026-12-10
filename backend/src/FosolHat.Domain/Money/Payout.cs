using FosolHat.Domain.Common;

namespace FosolHat.Domain.Money;

/// <summary>What one farmer gets in a <see cref="PayoutBatch"/>. Created only through its batch.</summary>
public class Payout : Entity
{
    // Needed by EF Core to load payouts from the database.
    private Payout()
    {
        FarmerName = "";
        PhoneNumber = "";
        HubName = "";
    }

    internal Payout(PayoutFarmer farmer)
    {
        FarmerId = farmer.FarmerId;
        FarmerName = farmer.Name;
        PhoneNumber = farmer.PhoneNumber;
        BkashNumber = farmer.BkashNumber;
        HubName = farmer.HubName;
        Amount = farmer.Amount;
    }

    public Guid FarmerId { get; private set; }

    /// <summary>The farmer's name, phone, bKash number and hub, copied in when the batch was built.</summary>
    public string FarmerName { get; private set; }

    public string PhoneNumber { get; private set; }

    /// <summary>Where the money goes; null = paid in cash at the hub.</summary>
    public string? BkashNumber { get; private set; }

    public string HubName { get; private set; }

    /// <summary>BDT, 2 decimals, more than 0.</summary>
    public decimal Amount { get; private set; }
}
