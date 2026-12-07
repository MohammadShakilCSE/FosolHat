using System.ComponentModel.DataAnnotations;
using FosolHat.Modules.Identity.Entities;

namespace FosolHat.Modules.Identity.Dtos;

/// <summary>A user as returned by the API.</summary>
/// <param name="Id">User id. The "sub" claim in the access token.</param>
/// <param name="PhoneNumber">Always "+8801XXXXXXXXX".</param>
/// <param name="Role">Buyer, HubAgent, Driver, Ops or Admin.</param>
/// <param name="IsActive">False when an admin has blocked the user.</param>
/// <param name="CreatedAt">First login.</param>
/// <param name="LastLoginAt">Last SMS login. Null if never (cannot happen today, kept for imported users).</param>
public record UserDto(
    Guid Id,
    string PhoneNumber,
    UserRole Role,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt)
{
    public static UserDto From(User user)
    {
        return new UserDto(
            user.Id,
            user.PhoneNumber,
            user.Role,
            user.IsActive,
            user.CreatedAt,
            user.LastLoginAt);
    }
}

/// <summary>Body for changing a user's role.</summary>
/// <param name="Role">Buyer, HubAgent, Driver, Ops or Admin.</param>
public record ChangeUserRoleRequest(
    // Without this, a number like 7 would be accepted as a role even though no such role exists.
    [EnumDataType(typeof(UserRole))] UserRole Role);
