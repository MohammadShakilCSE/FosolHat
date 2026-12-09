using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Services;

public class AdminOrderService : IAdminOrderService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IOrganizationLookup _organizationLookup;

    public AdminOrderService(IOrderRepository orderRepository, IOrganizationLookup organizationLookup)
    {
        _orderRepository = orderRepository;
        _organizationLookup = organizationLookup;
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
                order.Id, order.CycleId, order.OrganizationId, organizationName, order.Market, order.Status, order.FromStandingOrder,
                order.Lines.Count, order.Total, order.UpdatedAt));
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
