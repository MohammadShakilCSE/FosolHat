using FosolHat.Domain.Common;

namespace FosolHat.Domain.Identity;

/// <summary>
/// A buyer business or household: who orders, where it is delivered, and at which market's prices.
/// A buyer creates it and becomes its owner; the owner adds staff. A user belongs to at most one organization.
/// Orders belong to the organization, so every member sees and changes the same weekly order.
/// </summary>
public class Organization : Entity
{
    private readonly List<OrganizationMember> _members = new();

    // Needed by EF Core to load organizations from the database.
    private Organization()
    {
        Name = "";
        ContactPhone = "";
        DeliveryAddress = "";
        Area = "";
    }

    /// <param name="name">Business or household name.</param>
    /// <param name="type">Restaurant, Shop or Household.</param>
    /// <param name="contactPhone">Phone number for deliveries, normalized (+8801XXXXXXXXX, see <see cref="PhoneNumber"/>).</param>
    /// <param name="deliveryAddress">Where orders are delivered.</param>
    /// <param name="area">The neighbourhood, e.g. "Gulshan", used to plan delivery runs.</param>
    /// <param name="ownerUserId">The user creating it; they become the owner.</param>
    /// <param name="now">The current time (UTC).</param>
    public Organization(
        string name, OrganizationType type, string contactPhone, string deliveryAddress, string area, Guid ownerUserId, DateTimeOffset now)
    {
        Name = name.Trim();
        Type = type;
        ContactPhone = contactPhone;
        DeliveryAddress = deliveryAddress.Trim();
        Area = area.Trim();
        // Every new buyer starts on Dhaka prices; ops move buyers near a village hub to HubLocal.
        Market = Market.Dhaka;
        CreatedAt = now;
        UpdatedAt = now;
        _members.Add(new OrganizationMember(ownerUserId, OrganizationRole.Owner, now));
    }

    public string Name { get; private set; }
    public OrganizationType Type { get; private set; }

    /// <summary>Phone number for deliveries, "+8801XXXXXXXXX".</summary>
    public string ContactPhone { get; private set; }

    public string DeliveryAddress { get; private set; }

    /// <summary>The neighbourhood, e.g. "Gulshan".</summary>
    public string Area { get; private set; }

    /// <summary>
    /// The delivery slot new orders start with: households in the afternoon (someone is home), businesses in the
    /// morning (before they open). Buyers can change it on each order.
    /// </summary>
    public static DeliverySlot DefaultDeliverySlotFor(OrganizationType type)
    {
        if (type == OrganizationType.Household)
        {
            return DeliverySlot.Afternoon;
        }

        return DeliverySlot.Morning;
    }

    /// <summary>Which market's prices the organization orders at. Set by ops; Dhaka for new organizations.</summary>
    public Market Market { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<OrganizationMember> Members => _members;

    /// <summary>The member's role, or null if the user is not a member.</summary>
    public OrganizationRole? RoleOf(Guid userId)
    {
        var member = _members.Find(m => m.UserId == userId);
        return member?.Role;
    }

    /// <summary>Changes the name, type, contact phone and delivery address (contact phone already normalized).</summary>
    public void ChangeDetails(string name, OrganizationType type, string contactPhone, string deliveryAddress, string area, DateTimeOffset now)
    {
        Name = name.Trim();
        Type = type;
        ContactPhone = contactPhone;
        DeliveryAddress = deliveryAddress.Trim();
        Area = area.Trim();
        UpdatedAt = now;
    }

    /// <summary>Moves the organization to another market's prices (from its next new order on).</summary>
    public void ChangeMarket(Market market, DateTimeOffset now)
    {
        Market = market;
        UpdatedAt = now;
    }

    /// <summary>Adds a user as staff.</summary>
    public void AddStaff(Guid userId, DateTimeOffset now)
    {
        if (RoleOf(userId) != null)
        {
            throw new BusinessRuleException("organization.already_member", "This person is already a member of the organization.");
        }

        _members.Add(new OrganizationMember(userId, OrganizationRole.Staff, now));
        UpdatedAt = now;
    }

    /// <summary>Removes a staff member. The owner can't be removed.</summary>
    public void RemoveStaff(Guid userId, DateTimeOffset now)
    {
        var member = _members.Find(m => m.UserId == userId);
        if (member == null)
        {
            throw new BusinessRuleException("organization.not_member", "This person is not a member of the organization.");
        }

        if (member.Role == OrganizationRole.Owner)
        {
            throw new BusinessRuleException("organization.cannot_remove_owner", "The owner can't be removed from the organization.");
        }

        _members.Remove(member);
        UpdatedAt = now;
    }
}
