using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Ordering;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Ordering.Services;

public class OrderJobService : IOrderJobService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IOrderingUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OrderJobService> _logger;

    public OrderJobService(
        IOrderRepository orderRepository, IOrderingUnitOfWork unitOfWork, TimeProvider timeProvider, ILogger<OrderJobService> logger)
    {
        _orderRepository = orderRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<int> LockDueOrdersAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var orders = await _orderRepository.ListDraftsPastCutoffAsync(now, cancellationToken);

        foreach (var order in orders)
        {
            order.Lock(now);

            if (order.Status == OrderStatus.Locked)
            {
                _logger.LogInformation("Order {OrderId} locked with total {Total}", order.Id, order.Total);
            }
            else
            {
                _logger.LogInformation("Order {OrderId} was empty at the cut-off and is cancelled", order.Id);
            }
        }

        // If a buyer saved the same order a moment earlier, this save fails (row version) and the next run, a minute later, retries.
        if (orders.Count > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return orders.Count;
    }
}
