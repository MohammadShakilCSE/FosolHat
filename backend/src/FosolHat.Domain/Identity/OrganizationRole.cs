namespace FosolHat.Domain.Identity;

/// <summary>What a member may do in their organization.</summary>
public enum OrganizationRole
{
    /// <summary>Created the organization. Orders, edits its details and adds or removes staff. Exactly one per organization.</summary>
    Owner,

    /// <summary>Added by the owner. Orders for the organization and sees its orders.</summary>
    Staff,
}
