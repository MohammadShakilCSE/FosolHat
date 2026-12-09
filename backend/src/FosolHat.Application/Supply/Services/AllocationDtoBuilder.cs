using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Services;

/// <summary>
/// Turns allocations into <see cref="AllocationDto"/>s, adding the farmer's and hub's names and the cycle's date.
/// Shared by the ops and field services, which show allocations the same way.
/// </summary>
public class AllocationDtoBuilder
{
    private readonly IFarmerRepository _farmerRepository;
    private readonly IHubRepository _hubRepository;
    private readonly ICycleLookup _cycleLookup;

    public AllocationDtoBuilder(IFarmerRepository farmerRepository, IHubRepository hubRepository, ICycleLookup cycleLookup)
    {
        _farmerRepository = farmerRepository;
        _hubRepository = hubRepository;
        _cycleLookup = cycleLookup;
    }

    public async Task<List<AllocationDto>> BuildAsync(List<Allocation> allocations, CancellationToken cancellationToken)
    {
        // Everything is read once for the whole list, not once per allocation.
        var farmerIds = allocations.Select(a => a.FarmerId).Distinct().ToList();
        var farmers = await _farmerRepository.ListByIdsAsync(farmerIds, cancellationToken);
        var hubs = await _hubRepository.ListAsync(cancellationToken);

        var cycleOpenDates = new Dictionary<Guid, DateOnly?>();
        foreach (var cycleId in allocations.Select(a => a.CycleId).Distinct())
        {
            var cycle = await _cycleLookup.GetAsync(cycleId, cancellationToken);
            cycleOpenDates[cycleId] = cycle?.OpenDate;
        }

        var result = new List<AllocationDto>();
        foreach (var allocation in allocations)
        {
            var farmer = farmers.Find(f => f.Id == allocation.FarmerId);
            var hub = hubs.Find(h => h.Id == allocation.HubId);
            result.Add(AllocationDto.From(allocation, cycleOpenDates[allocation.CycleId], hub?.Name, farmer));
        }

        return result;
    }

    public async Task<AllocationDto> BuildAsync(Allocation allocation, CancellationToken cancellationToken)
    {
        var list = await BuildAsync([allocation], cancellationToken);
        return list[0];
    }
}
