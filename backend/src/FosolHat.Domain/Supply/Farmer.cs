using FosolHat.Domain.Common;

namespace FosolHat.Domain.Supply;

/// <summary>
/// A farmer who supplies a hub. Farmers don't log in: hub agents and ops keep their records, and farmers get SMS only.
/// </summary>
public class Farmer : Entity
{
    /// <summary>Most crops one farmer can have: more is almost certainly a mistake.</summary>
    public const int MaxCrops = 30;

    private readonly List<FarmerCrop> _crops = new();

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

    /// <summary>The products the farmer grows, one per product.</summary>
    public IReadOnlyList<FarmerCrop> Crops => _crops;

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

    /// <summary>
    /// Adds a crop, or changes its weekly quantity if the farmer already grows it. Throws
    /// <c>farmer.too_many_crops</c>, <c>farmer_crop.invalid_quantity</c>, <c>farmer_crop.whole_units_only</c>.
    /// </summary>
    /// <param name="product">The product, from Catalog.</param>
    /// <param name="weeklyQuantity">How much the farmer can usually bring in a week, or null when not known.</param>
    /// <param name="now">The current time (UTC).</param>
    public FarmerCrop SetCrop(CropProduct product, decimal? weeklyQuantity, DateTimeOffset now)
    {
        if (weeklyQuantity != null)
        {
            Allocation.CheckQuantity(weeklyQuantity.Value, product.WholeUnitsOnly, "farmer_crop");
        }

        var crop = _crops.Find(c => c.ProductId == product.ProductId);
        if (crop != null)
        {
            crop.ChangeWeeklyQuantity(weeklyQuantity, now);
        }
        else
        {
            if (_crops.Count >= MaxCrops)
            {
                throw new BusinessRuleException("farmer.too_many_crops", $"A farmer can have at most {MaxCrops} crops.");
            }

            crop = new FarmerCrop(product, weeklyQuantity, now);
            _crops.Add(crop);
        }

        UpdatedAt = now;
        return crop;
    }

    /// <summary>Removes a crop the farmer no longer grows. Throws <c>farmer_crop.not_found</c>.</summary>
    public void RemoveCrop(Guid productId, DateTimeOffset now)
    {
        var crop = _crops.Find(c => c.ProductId == productId);
        if (crop == null)
        {
            throw new BusinessRuleException("farmer_crop.not_found", "The farmer doesn't grow this product.");
        }

        _crops.Remove(crop);
        UpdatedAt = now;
    }

    /// <summary>True when the farmer grows this product.</summary>
    public bool Grows(Guid productId)
    {
        return _crops.Exists(c => c.ProductId == productId);
    }
}
