using FosolHat.Application.Supply.Dtos;

namespace FosolHat.Application.Supply.Services;

/// <summary>Ops and admins manage hubs and who works at them.</summary>
public interface IHubService
{
    /// <summary>All hubs, ordered by name, with their agents and farmer counts.</summary>
    Task<List<HubDto>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>One hub. Throws 404 <c>hub.not_found</c>.</summary>
    Task<HubDto> GetAsync(Guid hubId, CancellationToken cancellationToken);

    /// <summary>Creates a hub (active). Throws 409 <c>hub.name_taken</c>.</summary>
    Task<HubDto> CreateAsync(SaveHubRequest request, CancellationToken cancellationToken);

    /// <summary>Changes a hub's name and area. Throws 404 <c>hub.not_found</c>, 409 <c>hub.name_taken</c>.</summary>
    Task<HubDto> UpdateAsync(Guid hubId, SaveHubRequest request, CancellationToken cancellationToken);

    /// <summary>Closes a hub: no new farmers can be registered there.</summary>
    Task DeactivateAsync(Guid hubId, CancellationToken cancellationToken);

    /// <summary>Opens a closed hub again.</summary>
    Task ActivateAsync(Guid hubId, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a hub agent by phone number. The person needs an active account with the HubAgent role,
    /// and can work at one hub only.
    /// </summary>
    Task<HubDto> AddAgentAsync(Guid hubId, AddHubAgentRequest request, CancellationToken cancellationToken);

    /// <summary>Removes a hub agent from the hub (their account stays).</summary>
    Task<HubDto> RemoveAgentAsync(Guid hubId, Guid userId, CancellationToken cancellationToken);
}
