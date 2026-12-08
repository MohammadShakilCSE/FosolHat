namespace FosolHat.Domain.Identity;

/// <summary>
/// What a user may do. The names must match the constants in FosolHat.Application.Common.Roles (a test checks this).
/// Roles inside a business account (owner vs staff) will come with organizations, not here.
/// </summary>
public enum UserRole
{
    Buyer,
    HubAgent,
    Driver,
    Ops,
    Admin,
}
