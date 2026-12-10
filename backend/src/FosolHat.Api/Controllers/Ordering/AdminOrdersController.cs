using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Services;
using FosolHat.Domain.Ordering;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Ordering;

/// <summary>All buyers' orders, for ops: the list, one order's lines, and how much of each product was ordered per cycle.</summary>
[ApiController]
[Route("admin/orders")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminOrdersController : ControllerBase
{
    private readonly IAdminOrderService _adminOrderService;

    public AdminOrdersController(IAdminOrderService adminOrderService)
    {
        _adminOrderService = adminOrderService;
    }

    /// <summary>Lists orders without their lines, newest first, at most 500.</summary>
    /// <param name="cycleId">Only this cycle's orders. Leave empty for all.</param>
    /// <param name="status">Only orders in this status. Leave empty for all.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<AdminOrderSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<AdminOrderSummaryDto>>> GetAll(
        [FromQuery] Guid? cycleId, [FromQuery] OrderStatus? status, CancellationToken cancellationToken)
    {
        var orders = await _adminOrderService.GetAllAsync(cycleId, status, cancellationToken);
        return Ok(orders);
    }

    /// <summary>Gets one order with its lines.</summary>
    /// <response code="404">`order.not_found`.</response>
    [HttpGet("{orderId:guid}")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> Get(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await _adminOrderService.GetAsync(orderId, cancellationToken);
        return Ok(order);
    }

    /// <summary>
    /// Locks an order that is on hold (a prepaid buyer whose wallet didn't cover it at the cut-off) without waiting for
    /// payment, e.g. when the buyer will pay the driver. It is then delivered like any locked order.
    /// </summary>
    /// <response code="404">`order.not_found`.</response>
    /// <response code="409">`order.not_on_hold`: the order isn't on hold (any more); `request.conflict`: the job changed it at the same moment.</response>
    [HttpPost("{orderId:guid}/release-hold")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDto>> ReleaseHold(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await _adminOrderService.ReleaseHoldAsync(orderId, cancellationToken);
        return Ok(order);
    }

    /// <summary>Cancels an order that is on hold now, without waiting for its hold to end.</summary>
    /// <response code="404">`order.not_found`.</response>
    /// <response code="409">`order.not_on_hold`: the order isn't on hold (any more); `request.conflict`: the job changed it at the same moment.</response>
    [HttpPost("{orderId:guid}/cancel-hold")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDto>> CancelHold(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await _adminOrderService.CancelHoldAsync(orderId, cancellationToken);
        return Ok(order);
    }

    /// <summary>
    /// How much of each product buyers ordered in the cycle (draft, on hold and locked orders; cancelled ones are left out),
    /// largest amount first. Before the cut-off the numbers can still change.
    /// </summary>
    /// <param name="cycleId">The cycle (week).</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet("demand")]
    [ProducesResponseType<List<ProductDemandDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<ProductDemandDto>>> GetDemand([FromQuery] Guid cycleId, CancellationToken cancellationToken)
    {
        var demand = await _adminOrderService.GetDemandAsync(cycleId, cancellationToken);
        return Ok(demand);
    }
}
