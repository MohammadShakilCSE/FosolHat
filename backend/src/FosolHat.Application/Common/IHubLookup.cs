namespace FosolHat.Application.Common;

/// <summary>
/// Read-only facts about village hubs, for business areas other than Supply (Fulfillment: which hub packs a delivery).
/// Implemented by the Supply area in Infrastructure.
/// </summary>
public interface IHubLookup
{
    /// <summary>The hub with this id, or null.</summary>
    Task<HubInfo?> GetAsync(Guid hubId, CancellationToken cancellationToken);

    /// <summary>All hubs, open and closed, ordered by name.</summary>
    Task<List<HubInfo>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The hub this hub agent works at, or null if they haven't been added to one.</summary>
    Task<HubInfo?> GetForAgentAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>A hub, as other business areas see it.</summary>
/// <param name="Id">Hub id.</param>
/// <param name="Name">E.g. "Savar hub".</param>
/// <param name="IsActive">False when the hub is closed.</param>
public record HubInfo(Guid Id, string Name, bool IsActive);
