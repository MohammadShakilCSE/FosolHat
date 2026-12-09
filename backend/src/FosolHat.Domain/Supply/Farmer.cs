using FosolHat.Domain.Common;

namespace FosolHat.Domain.Supply;

/// <summary>
/// A farmer who supplies a hub. Farmers don't log in: hub agents and ops keep their records, and farmers get SMS only.
/// </summary>
public class Farmer : Entity
{
    // Needed by EF Core to load farmers from the database.
    private Farmer()
    {
        Name = "";
        PhoneNumber = "";
        Village = "";
    }

    /// <param name="hubId">The hub the farmer brings the harvest to.</param>
    /// <param name="name">Full name.</param>
    /// <param name="phoneNumber">Mobile number, normalized (+8801XXXXXXXXX). One farmer per number.</param>
    /// <param name="village">Village (and union) where the farm is.</param>
    /// <param name="bkashNumber">bKash number for payments, normalized; null if paid in cash.</param>
    /// <param name="registeredByUserId">The agent or ops user who registered the farmer.</param>
    /// <param name="now">The current time (UTC).</param>
    public Farmer(Guid hubId, string name, string phoneNumber, string village, string? bkashNumber, Guid registeredByUserId, DateTimeOffset now)
    {
        HubId = hubId;
        Name = name;
        PhoneNumber = phoneNumber;
        Village = village;
        BkashNumber = bkashNumber;
        RegisteredByUserId = registeredByUserId;
        IsActive = true;
        CreatedAt = now;
        UpdatedAt = now;
    }

    /// <summary>The hub the farmer brings the harvest to.</summary>
    public Guid HubId { get; private set; }

    public string Name { get; private set; }

    /// <summary>Mobile number for SMS, normalized (+8801XXXXXXXXX). Unique.</summary>
    public string PhoneNumber { get; private set; }

    /// <summary>Village (and union) where the farm is.</summary>
    public string Village { get; private set; }

    /// <summary>bKash number for payouts, normalized; null if paid in cash.</summary>
    public string? BkashNumber { get; private set; }

    /// <summary>False when the farmer no longer supplies us. Never deleted, because harvests and payouts point to them.</summary>
    public bool IsActive { get; private set; }

    /// <summary>The agent or ops user who registered the farmer (Identity).</summary>
    public Guid RegisteredByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void ChangeDetails(string name, string phoneNumber, string village, string? bkashNumber, DateTimeOffset now)
    {
        Name = name;
        PhoneNumber = phoneNumber;
        Village = village;
        BkashNumber = bkashNumber;
        UpdatedAt = now;
    }

    /// <summary>Moves the farmer to another hub (ops only; agents can't move farmers out of their hub).</summary>
    public void MoveToHub(Guid hubId, DateTimeOffset now)
    {
        HubId = hubId;
        UpdatedAt = now;
    }

    public void Deactivate(DateTimeOffset now)
    {
        IsActive = false;
        UpdatedAt = now;
    }

    public void Activate(DateTimeOffset now)
    {
        IsActive = true;
        UpdatedAt = now;
    }
}
