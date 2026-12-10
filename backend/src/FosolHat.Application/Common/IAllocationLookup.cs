namespace FosolHat.Application.Common;

/// <summary>
/// What farmers are asked to supply, for business areas other than Supply (Notifications: the farmers' weekly SMS).
/// Implemented by the Supply area in Infrastructure.
/// </summary>
public interface IAllocationLookup
{
    /// <summary>
    /// Every farmer with allocations in the cycle (only at <paramref name="hubId"/> if given), with what they should bring,
    /// ordered by hub and name.
    /// </summary>
    Task<List<FarmerAllocationInfo>> ListByFarmerAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken);
}

/// <summary>One farmer's allocations for a cycle.</summary>
/// <param name="FarmerId">Farmer id.</param>
/// <param name="FarmerName">The farmer's name.</param>
/// <param name="PhoneNumber">The farmer's phone number, e.g. "+8801712345678".</param>
/// <param name="HubName">The hub to bring the harvest to.</param>
/// <param name="Items">What to bring, by product name.</param>
public record FarmerAllocationInfo(
    Guid FarmerId,
    string FarmerName,
    string PhoneNumber,
    string HubName,
    List<AllocationItemInfo> Items);

/// <summary>One product a farmer is asked to bring.</summary>
/// <param name="ProductNameBn">Product name in Bangla.</param>
/// <param name="Quantity">How many units.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
public record AllocationItemInfo(string ProductNameBn, decimal Quantity, string Unit);
