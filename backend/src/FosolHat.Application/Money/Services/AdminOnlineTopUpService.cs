using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Services;

public class AdminOnlineTopUpService : IAdminOnlineTopUpService
{
    private readonly IOnlineTopUpRepository _topUpRepository;
    private readonly IOrganizationLookup _organizationLookup;

    public AdminOnlineTopUpService(IOnlineTopUpRepository topUpRepository, IOrganizationLookup organizationLookup)
    {
        _topUpRepository = topUpRepository;
        _organizationLookup = organizationLookup;
    }

    public async Task<List<AdminOnlineTopUpDto>> ListAsync(OnlineTopUpStatus? status, CancellationToken cancellationToken)
    {
        var topUps = await _topUpRepository.ListAsync(status, cancellationToken);

        var organizationIds = topUps.Select(t => t.OrganizationId).Distinct().ToList();
        var organizations = await _organizationLookup.ListByIdsAsync(organizationIds, cancellationToken);
        var namesById = organizations.ToDictionary(o => o.Id, o => o.Name);

        var result = new List<AdminOnlineTopUpDto>();
        foreach (var topUp in topUps)
        {
            namesById.TryGetValue(topUp.OrganizationId, out var name);
            result.Add(new AdminOnlineTopUpDto(
                OnlineTopUpDto.From(topUp), topUp.OrganizationId, name, topUp.ProviderPaymentId, topUp.FailureReason));
        }

        return result;
    }
}
