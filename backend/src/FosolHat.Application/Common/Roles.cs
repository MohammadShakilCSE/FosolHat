namespace FosolHat.Application.Common;

/// <summary>
/// Role names used in login tokens and in <c>[Authorize(Roles = ...)]</c> on controllers.
/// They must match the names of the Identity module's <c>UserRole</c> enum (a test checks this).
/// </summary>
public static class Roles
{
    /// <summary>Default role for anyone who logs in: restaurants, shops and households.</summary>
    public const string Buyer = "Buyer";

    /// <summary>Village hub staff: farmers, harvest logs, packing.</summary>
    public const string HubAgent = "HubAgent";

    /// <summary>Delivers orders and records proof of delivery.</summary>
    public const string Driver = "Driver";

    /// <summary>Fosol Hat operations team: catalog, prices, cycles, complaints.</summary>
    public const string Ops = "Ops";

    /// <summary>Full access, including managing users and their roles.</summary>
    public const string Admin = "Admin";

    /// <summary>For <c>[Authorize(Roles = Roles.OpsOrAdmin)]</c>: either role is allowed.</summary>
    public const string OpsOrAdmin = Ops + "," + Admin;
}
