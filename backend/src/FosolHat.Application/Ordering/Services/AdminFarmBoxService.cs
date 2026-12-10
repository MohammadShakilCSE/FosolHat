using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Services;

public class AdminFarmBoxService : IAdminFarmBoxService
{
    private readonly IFarmBoxRepository _farmBoxRepository;
    private readonly IFarmBoxWeekRepository _weekRepository;
    private readonly IFarmBoxSubscriptionRepository _subscriptionRepository;
    private readonly ICycleLookup _cycleLookup;
    private readonly ICatalogLookup _catalogLookup;
    private readonly IOrderingUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public AdminFarmBoxService(
        IFarmBoxRepository farmBoxRepository,
        IFarmBoxWeekRepository weekRepository,
        IFarmBoxSubscriptionRepository subscriptionRepository,
        ICycleLookup cycleLookup,
        ICatalogLookup catalogLookup,
        IOrderingUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _farmBoxRepository = farmBoxRepository;
        _weekRepository = weekRepository;
        _subscriptionRepository = subscriptionRepository;
        _cycleLookup = cycleLookup;
        _catalogLookup = catalogLookup;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<FarmBoxDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var boxes = await _farmBoxRepository.ListAsync(includeInactive: true, cancellationToken);
        var subscriberCounts = await _subscriptionRepository.CountActiveByBoxAsync(cancellationToken);

        var result = new List<FarmBoxDto>();
        foreach (var box in boxes)
        {
            result.Add(FarmBoxDto.From(box, subscriberCounts.GetValueOrDefault(box.Id)));
        }

        return result;
    }

    public async Task<FarmBoxDto> CreateAsync(SaveFarmBoxRequest request, CancellationToken cancellationToken)
    {
        var box = new FarmBox(
            request.NameEn.Trim(), request.NameBn.Trim(), Clean(request.DescriptionEn), Clean(request.DescriptionBn), request.ApproxPrice,
            _timeProvider.GetUtcNow());
        _farmBoxRepository.Add(box);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return FarmBoxDto.From(box, 0);
    }

    public async Task<FarmBoxDto> UpdateAsync(Guid farmBoxId, SaveFarmBoxRequest request, CancellationToken cancellationToken)
    {
        var box = await LoadBoxAsync(farmBoxId, cancellationToken);

        box.ChangeDetails(
            request.NameEn.Trim(), request.NameBn.Trim(), Clean(request.DescriptionEn), Clean(request.DescriptionBn), request.ApproxPrice,
            _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var subscriberCounts = await _subscriptionRepository.CountActiveByBoxAsync(cancellationToken);
        return FarmBoxDto.From(box, subscriberCounts.GetValueOrDefault(box.Id));
    }

    public async Task DeactivateAsync(Guid farmBoxId, CancellationToken cancellationToken)
    {
        var box = await LoadBoxAsync(farmBoxId, cancellationToken);
        box.Deactivate(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ActivateAsync(Guid farmBoxId, CancellationToken cancellationToken)
    {
        var box = await LoadBoxAsync(farmBoxId, cancellationToken);
        box.Activate(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<FarmBoxWeekDto> GetWeekAsync(Guid farmBoxId, Guid cycleId, CancellationToken cancellationToken)
    {
        await LoadBoxAsync(farmBoxId, cancellationToken);
        await LoadCycleAsync(cycleId, cancellationToken);

        var week = await _weekRepository.GetAsync(farmBoxId, cycleId, cancellationToken);
        return await ToDtoAsync(farmBoxId, cycleId, week, cancellationToken);
    }

    public async Task<FarmBoxWeekDto> SaveWeekAsync(
        Guid farmBoxId, Guid cycleId, SaveFarmBoxWeekRequest request, CancellationToken cancellationToken)
    {
        await LoadBoxAsync(farmBoxId, cancellationToken);
        var cycle = await LoadCycleAsync(cycleId, cancellationToken);
        var now = _timeProvider.GetUtcNow();
        EnsureBeforeCutoff(cycle, now);

        // A box may hold anything on the cycle's price lists; each subscriber's order then uses their own market's price.
        var prices = await _catalogLookup.GetPricesAsync(cycleId, Market.Dhaka, cancellationToken);
        prices.AddRange(await _catalogLookup.GetPricesAsync(cycleId, Market.HubLocal, cancellationToken));

        var items = new List<FarmBoxItemInput>();
        foreach (var requestItem in request.Items)
        {
            var price = prices.Find(p => p.ProductId == requestItem.ProductId);
            if (price == null)
            {
                throw new BusinessRuleException("farm_box.product_not_priced", "A product in the box isn't on this week's price list.");
            }

            items.Add(new FarmBoxItemInput(price.ProductId, price.NameBn, price.NameEn, price.Unit, requestItem.Quantity));
        }

        var week = await _weekRepository.GetAsync(farmBoxId, cycleId, cancellationToken);
        if (week == null)
        {
            week = new FarmBoxWeek(farmBoxId, cycleId, now);
            _weekRepository.Add(week);
        }

        week.SetItems(items, now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(farmBoxId, cycleId, week, cancellationToken);
    }

    public async Task<FarmBoxWeekDto> SendWeekAsync(Guid farmBoxId, Guid cycleId, CancellationToken cancellationToken)
    {
        var box = await LoadBoxAsync(farmBoxId, cancellationToken);
        var cycle = await LoadCycleAsync(cycleId, cancellationToken);
        var now = _timeProvider.GetUtcNow();
        EnsureBeforeCutoff(cycle, now);

        if (!box.IsActive)
        {
            throw new BusinessRuleException("farm_box.inactive", "This box is no longer offered.");
        }

        var week = await _weekRepository.GetAsync(farmBoxId, cycleId, cancellationToken);
        if (week == null)
        {
            throw new BusinessRuleException("farm_box_week.empty", "Add products to the box before sending it.");
        }

        week.Send(now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(farmBoxId, cycleId, week, cancellationToken);
    }

    private async Task<FarmBoxWeekDto> ToDtoAsync(Guid farmBoxId, Guid cycleId, FarmBoxWeek? week, CancellationToken cancellationToken)
    {
        var dhakaPrices = await _catalogLookup.GetPricesAsync(cycleId, Market.Dhaka, cancellationToken);
        return FarmBoxWeekDto.From(farmBoxId, cycleId, week, dhakaPrices);
    }

    // After the cut-off, orders are final: a box sent then would never reach anyone.
    private static void EnsureBeforeCutoff(CycleInfo cycle, DateTimeOffset now)
    {
        if (!cycle.IsAcceptingOrders(now))
        {
            throw new BusinessRuleException("farm_box_week.cycle_closed", "This week no longer takes orders.");
        }
    }

    private async Task<FarmBox> LoadBoxAsync(Guid farmBoxId, CancellationToken cancellationToken)
    {
        var box = await _farmBoxRepository.GetByIdAsync(farmBoxId, cancellationToken);
        if (box == null)
        {
            throw new NotFoundException("farm_box.not_found", "There is no farm box with this id.");
        }

        return box;
    }

    private async Task<CycleInfo> LoadCycleAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var cycle = await _cycleLookup.GetAsync(cycleId, cancellationToken);
        if (cycle == null)
        {
            throw new NotFoundException("cycle.not_found", "There is no cycle with this id.");
        }

        return cycle;
    }

    private static string? Clean(string? text)
    {
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
