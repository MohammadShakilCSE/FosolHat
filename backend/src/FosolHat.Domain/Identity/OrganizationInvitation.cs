using FosolHat.Domain.Common;

namespace FosolHat.Domain.Identity;

/// <summary>
/// The owner asked someone to join the organization as staff. The person joins only when they accept it after logging
/// in with that phone number, so nobody can be put into an organization without agreeing. Created and removed only
/// through the organization.
/// </summary>
public class OrganizationInvitation : Entity
{
    // Needed by EF Core to load invitations from the database.
    private OrganizationInvitation()
    {
        PhoneNumber = "";
    }

    // Internal: only Organization creates its invitations.
    internal OrganizationInvitation(string phoneNumber, DateTimeOffset now)
    {
        PhoneNumber = phoneNumber;
        InvitedAt = now;
    }

    /// <summary>Who is invited, "+8801XXXXXXXXX". Only the user logged in with this number can accept.</summary>
    public string PhoneNumber { get; private set; }

    public DateTimeOffset InvitedAt { get; private set; }
}
