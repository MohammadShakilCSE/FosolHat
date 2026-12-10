using System.ComponentModel.DataAnnotations;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using FosolHat.Domain.Identity;

namespace FosolHat.Application.Identity.Dtos;

/// <summary>A buyer organization with its members.</summary>
/// <param name="Id">Organization id.</param>
/// <param name="Name">Business or household name.</param>
/// <param name="Type">Restaurant, Shop or Household.</param>
/// <param name="ContactPhone">Phone number for deliveries, "+8801XXXXXXXXX".</param>
/// <param name="DeliveryAddress">Where orders are delivered.</param>
/// <param name="Area">The neighbourhood, e.g. "Gulshan".</param>
/// <param name="Market">Whose prices it orders at: Dhaka or HubLocal. Set by ops.</param>
/// <param name="MyRole">The caller's role (Owner or Staff); null when an admin is looking.</param>
/// <param name="Members">Owner first, then staff in the order they were added.</param>
/// <param name="Invitations">Invitations not yet accepted or declined, oldest first. Shown to the owner only; empty for staff.</param>
/// <param name="CreatedAt">When it was created (UTC).</param>
public record OrganizationDto(
    Guid Id,
    string Name,
    OrganizationType Type,
    string ContactPhone,
    string DeliveryAddress,
    string Area,
    Market Market,
    OrganizationRole? MyRole,
    List<OrganizationMemberDto> Members,
    List<OrganizationInvitationDto> Invitations,
    DateTimeOffset CreatedAt)
{
    /// <param name="organization">The organization with its members.</param>
    /// <param name="phoneNumbers">Each member's phone number, by user id.</param>
    /// <param name="callerUserId">The buyer asking (for <see cref="MyRole"/>), or null for an admin.</param>
    /// <remarks>Staff don't see the invitations: who else the owner asked to join is the owner's business.</remarks>
    public static OrganizationDto From(Organization organization, Dictionary<Guid, string> phoneNumbers, Guid? callerUserId)
    {
        // Owner first, then staff in the order they were added.
        var members = new List<OrganizationMemberDto>();
        foreach (var member in organization.Members.OrderBy(m => m.Role).ThenBy(m => m.AddedAt))
        {
            phoneNumbers.TryGetValue(member.UserId, out var phoneNumber);
            members.Add(new OrganizationMemberDto(member.UserId, phoneNumber ?? "", member.Role, member.AddedAt));
        }

        OrganizationRole? myRole = null;
        if (callerUserId != null)
        {
            myRole = organization.RoleOf(callerUserId.Value);
        }

        var invitations = new List<OrganizationInvitationDto>();
        if (myRole != OrganizationRole.Staff)
        {
            foreach (var invitation in organization.Invitations.OrderBy(i => i.InvitedAt))
            {
                invitations.Add(new OrganizationInvitationDto(invitation.Id, invitation.PhoneNumber, invitation.InvitedAt));
            }
        }

        return new OrganizationDto(
            organization.Id, organization.Name, organization.Type, organization.ContactPhone, organization.DeliveryAddress,
            organization.Area, organization.Market, myRole, members, invitations, organization.CreatedAt);
    }
}

/// <summary>A member of an organization.</summary>
/// <param name="UserId">User id.</param>
/// <param name="PhoneNumber">The member's login phone number.</param>
/// <param name="Role">Owner or Staff.</param>
/// <param name="AddedAt">When they joined (UTC).</param>
public record OrganizationMemberDto(Guid UserId, string PhoneNumber, OrganizationRole Role, DateTimeOffset AddedAt);

/// <summary>An invitation the owner sent and nobody has answered yet.</summary>
/// <param name="Id">Invitation id (to cancel it).</param>
/// <param name="PhoneNumber">Who is invited, "+8801XXXXXXXXX".</param>
/// <param name="InvitedAt">When (UTC).</param>
public record OrganizationInvitationDto(Guid Id, string PhoneNumber, DateTimeOffset InvitedAt);

/// <summary>An invitation for the logged-in user to join an organization as staff.</summary>
/// <param name="Id">Invitation id (to accept or decline it).</param>
/// <param name="OrganizationId">The organization.</param>
/// <param name="OrganizationName">Its name, so the user knows who is asking.</param>
/// <param name="OrganizationType">Restaurant, Shop or Household.</param>
/// <param name="Area">Its neighbourhood.</param>
/// <param name="InvitedAt">When (UTC).</param>
public record MyInvitationDto(
    Guid Id, Guid OrganizationId, string OrganizationName, OrganizationType OrganizationType, string Area, DateTimeOffset InvitedAt);

/// <summary>One organization in the admin list.</summary>
/// <param name="Id">Organization id.</param>
/// <param name="Name">Business or household name.</param>
/// <param name="Type">Restaurant, Shop or Household.</param>
/// <param name="Area">The neighbourhood.</param>
/// <param name="Market">Dhaka or HubLocal.</param>
/// <param name="MemberCount">Owner plus staff.</param>
/// <param name="CreatedAt">When it was created (UTC).</param>
public record OrganizationSummaryDto(
    Guid Id, string Name, OrganizationType Type, string Area, Market Market, int MemberCount, DateTimeOffset CreatedAt)
{
    public static OrganizationSummaryDto From(Organization organization)
    {
        return new OrganizationSummaryDto(
            organization.Id, organization.Name, organization.Type, organization.Area, organization.Market,
            organization.Members.Count, organization.CreatedAt);
    }
}

/// <summary>Body for creating or changing an organization's details.</summary>
/// <param name="Name">Business or household name, 2–150 characters.</param>
/// <param name="Type">Restaurant, Shop or Household.</param>
/// <param name="ContactPhone">Bangladeshi mobile number for deliveries, e.g. 01712345678.</param>
/// <param name="DeliveryAddress">Full delivery address, 5–500 characters.</param>
/// <param name="Area">Neighbourhood, e.g. "Gulshan", 2–100 characters.</param>
public record SaveOrganizationRequest(
    [Required][StringLength(150, MinimumLength = 2)] string Name,
    [EnumDataType(typeof(OrganizationType))] OrganizationType Type,
    [Required][BangladeshMobileNumber] string ContactPhone,
    [Required][StringLength(500, MinimumLength = 5)] string DeliveryAddress,
    [Required][StringLength(100, MinimumLength = 2)] string Area);

/// <summary>Body for inviting someone to join as staff.</summary>
/// <param name="PhoneNumber">Their Bangladeshi mobile number. They log in with it and accept the invitation.</param>
public record InviteStaffRequest([Required][BangladeshMobileNumber] string PhoneNumber);

/// <summary>Body for changing an organization's market.</summary>
/// <param name="Market">Dhaka or HubLocal.</param>
public record ChangeMarketRequest([EnumDataType(typeof(Market))] Market Market);
