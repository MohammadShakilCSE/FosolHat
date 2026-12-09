using FosolHat.Application.Supply.Dtos;

namespace FosolHat.Application.Supply.Services;

/// <summary>
/// What a logged-in hub agent does in the field: see their hub, and register and update its farmers.
/// Every method throws 403 <c>field.no_hub</c> if the agent hasn't been added to a hub yet.
/// </summary>
public interface IFieldService
{
    /// <summary>The hub the agent works at.</summary>
    Task<HubDto> GetMyHubAsync(CancellationToken cancellationToken);

    /// <summary>The hub's farmers (active and not), ordered by name, filtered by a search text when given.</summary>
    Task<List<FarmerDto>> GetMyFarmersAsync(string? search, CancellationToken cancellationToken);

    /// <summary>Registers a farmer at the agent's hub. Throws 409 <c>hub.inactive</c>, <c>farmer.phone_taken</c>.</summary>
    Task<FarmerDto> RegisterFarmerAsync(SaveFieldFarmerRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Changes a farmer of the agent's hub. Throws 404 <c>farmer.not_found</c>, 403 <c>farmer.not_in_your_hub</c>,
    /// 409 <c>farmer.phone_taken</c>.
    /// </summary>
    Task<FarmerDto> UpdateFarmerAsync(Guid farmerId, SaveFieldFarmerRequest request, CancellationToken cancellationToken);
}
