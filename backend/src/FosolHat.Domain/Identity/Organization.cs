using FosolHat.Domain.Common;

namespace FosolHat.Domain.Identity;

/// <summary>
/// A buyer business or household: who orders, where it is delivered, and at which market's prices.
/// A buyer creates it and becomes its owner; the owner invites staff, who join by accepting. A user belongs to at most one organization.
/// Orders belong to the organization, so every member sees and changes the same weekly order.
/// </summary>
public class Organization : Entity
{
    /// <summary>The most invitations waiting at once, so one organization can't invite half the country.</summary>
    public const int MaxPendingInvitations = 20;

    private readonly List<OrganizationMember> _members = new();
    private readonly List<OrganizationInvitation> _invitations = new();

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

    /// <summary>Invitations nobody has accepted or declined yet.</summary>
    public IReadOnlyList<OrganizationInvitation> Invitations => _invitations;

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

    /// <summary>Invites a phone number (already normalized) to join as staff. They join when they accept.</summary>
    public OrganizationInvitation Invite(string phoneNumber, DateTimeOffset now)
    {
        if (_invitations.Exists(i => i.PhoneNumber == phoneNumber))
        {
            throw new BusinessRuleException("organization.already_invited", "This number has already been invited.");
        }

        if (_invitations.Count >= MaxPendingInvitations)
        {
            throw new BusinessRuleException(
                "organization.too_many_invitations", $"At most {MaxPendingInvitations} invitations can wait at once. Cancel some first.");
        }

        var invitation = new OrganizationInvitation(phoneNumber, now);
        _invitations.Add(invitation);
        UpdatedAt = now;
        return invitation;
    }

    /// <summary>The owner takes an invitation back.</summary>
    public void CancelInvitation(Guid invitationId, DateTimeOffset now)
    {
        var invitation = FindInvitation(invitationId);
        _invitations.Remove(invitation);
        UpdatedAt = now;
    }

    /// <summary>
    /// The invited person joins as staff. <paramref name="phoneNumber"/> is the phone number they are logged in with:
    /// an invitation for another number is treated as not found, so it can't be accepted by someone else.
    /// </summary>
    public void AcceptInvitation(Guid invitationId, Guid userId, string phoneNumber, DateTimeOffset now)
    {
        var invitation = FindInvitationFor(invitationId, phoneNumber);

        if (RoleOf(userId) != null)
        {
            throw new BusinessRuleException("organization.already_member", "You are already a member of this organization.");
        }

        _invitations.Remove(invitation);
        _members.Add(new OrganizationMember(userId, OrganizationRole.Staff, now));
        UpdatedAt = now;
    }

    /// <summary>The invited person says no. The invitation is removed.</summary>
    public void DeclineInvitation(Guid invitationId, string phoneNumber, DateTimeOffset now)
    {
        var invitation = FindInvitationFor(invitationId, phoneNumber);
        _invitations.Remove(invitation);
        UpdatedAt = now;
    }

    /// <summary>A staff member leaves. The owner can't leave: the organization would have nobody in charge.</summary>
    public void Leave(Guid userId, DateTimeOffset now)
    {
        var member = _members.Find(m => m.UserId == userId);
        if (member == null)
        {
            throw new BusinessRuleException("organization.not_member", "You are not a member of this organization.");
        }

        if (member.Role == OrganizationRole.Owner)
        {
            throw new BusinessRuleException("organization.owner_cannot_leave", "The owner can't leave the organization.");
        }

        _members.Remove(member);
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

    private OrganizationInvitation FindInvitation(Guid invitationId)
    {
        var invitation = _invitations.Find(i => i.Id == invitationId);
        if (invitation == null)
        {
            throw new BusinessRuleException("organization.invitation_not_found", "This invitation no longer exists.");
        }

        return invitation;
    }

    private OrganizationInvitation FindInvitationFor(Guid invitationId, string phoneNumber)
    {
        var invitation = FindInvitation(invitationId);
        if (invitation.PhoneNumber != phoneNumber)
        {
            // Same answer as "doesn't exist": nobody learns about invitations meant for someone else.
            throw new BusinessRuleException("organization.invitation_not_found", "This invitation no longer exists.");
        }

        return invitation;
    }
}
