using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Ordering;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Ordering.Services;

public class AdminOrderService : IAdminOrderService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly IOrderingUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AdminOrderService> _logger;

    public AdminOrderService(
        IOrderRepository orderRepository,
        IOrganizationLookup organizationLookup,
        IOrderingUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        TimeProvider timeProvider,
        ILogger<AdminOrderService> logger)
    {
        _orderRepository = orderRepository;
        _organizationLookup = organizationLookup;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<OrderDto> ReleaseHoldAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await GetTrackedAsync(orderId, cancellationToken);
        order.Release(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Order {OrderId} released from hold by user {UserId}", order.Id, _currentUser.UserId);
        return OrderDto.From(order);
    }

    public async Task<OrderDto> CancelHoldAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await GetTrackedAsync(orderId, cancellationToken);
        order.CancelHold(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Held order {OrderId} cancelled by user {UserId}", order.Id, _currentUser.UserId);
        return OrderDto.From(order);
    }

    private async Task<Order> GetTrackedAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await _orderRepository.GetByIdAsync(orderId, cancellationToken);
        if (order == null)
        {
            throw new NotFoundException("order.not_found", "There is no order with this id.");
        }

        return order;
    }

    public async Task<List<AdminOrderSummaryDto>> GetAllAsync(Guid? cycleId, OrderStatus? status, CancellationToken cancellationToken)
    {
        var orders = await _orderRepository.ListAsync(cycleId, status, cancellationToken);

        var organizationIds = orders.Select(order => order.OrganizationId).Distinct().ToList();
        var organizations = await _organizationLookup.ListByIdsAsync(organizationIds, cancellationToken);
        var namesById = organizations.ToDictionary(o => o.Id, o => o.Name);

        var result = new List<AdminOrderSummaryDto>();
        foreach (var order in orders)
        {
            namesById.TryGetValue(order.OrganizationId, out var organizationName);
            result.Add(new AdminOrderSummaryDto(
                order.Id, order.CycleId, order.OrganizationId, organizationName, order.Market, order.Status, order.FromStandingOrder, order.FarmBoxId != null,
                order.Lines.Count, order.Total, order.UpdatedAt, order.Status == OrderStatus.OnHold ? order.HoldUntil : null));
        }

        return result;
    }

    public async Task<OrderDto> GetAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await _orderRepository.GetByIdAsync(orderId, cancellationToken);
        if (order == null)
        {
            throw new NotFoundException("order.not_found", "There is no order with this id.");
        }

        return OrderDto.From(order);
    }

    public async Task<List<ProductDemandDto>> GetDemandAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var orders = await _orderRepository.ListAsync(cycleId, status: null, cancellationToken);

        // Add up every line per product. The names and unit come from the first line seen (they are the same in every order).
        var demandByProduct = new Dictionary<Guid, ProductDemandDto>();
        foreach (var order in orders)
        {
            if (order.Status == OrderStatus.Cancelled)
            {
                continue;
            }

            foreach (var line in order.Lines)
            {
                if (demandByProduct.TryGetValue(line.ProductId, out var demand))
                {
                    demandByProduct[line.ProductId] = demand with
                    {
                        TotalQuantity = demand.TotalQuantity + line.Quantity,
                        OrderCount = demand.OrderCount + 1,
                        TotalAmount = demand.TotalAmount + line.LineTotal,
                    };
                }
                else
                {
                    demandByProduct[line.ProductId] = new ProductDemandDto(
                        line.ProductId, line.ProductNameBn, line.ProductNameEn, line.Unit, line.Quantity, 1, line.LineTotal);
                }
            }
        }

        return demandByProduct.Values.OrderByDescending(demand => demand.TotalAmount).ToList();
    }
}
