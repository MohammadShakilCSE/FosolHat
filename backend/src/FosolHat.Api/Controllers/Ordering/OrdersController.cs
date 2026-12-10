using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Ordering;

/// <summary>
/// The logged-in buyer's organization's weekly orders. An organization has at most one order per cycle (week), shared by all
/// its members. It is created by setting its first line, can change until the cycle's cut-off, and is then locked
/// automatically. Payment is collected on delivery.
/// </summary>
[ApiController]
[Route("orders")]
[Authorize(Roles = Roles.Buyer)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    /// <summary>The caller's organization's orders, newest first (at most 100). Empty when the caller has no organization yet.</summary>
    /// <param name="cycleId">Only this cycle's order (a list of zero or one). Leave empty for all.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<OrderDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<OrderDto>>> GetMine([FromQuery] Guid? cycleId, CancellationToken cancellationToken)
    {
        var orders = await _orderService.GetMyOrdersAsync(cycleId, cancellationToken);
        return Ok(orders);
    }

    /// <summary>One of the caller's organization's orders, with its lines.</summary>
    /// <response code="403">`order.not_yours`.</response>
    /// <response code="404">`order.not_found`.</response>
    [HttpGet("{orderId:guid}")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> Get(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await _orderService.GetMyOrderAsync(orderId, cancellationToken);
        return Ok(order);
    }

    /// <summary>
    /// Sets how much of a product the caller's organization orders in this cycle; 0 takes it out. Creates the organization's
    /// order for the cycle on the first call. The price is this week's published price for the organization's market.
    /// On a cancelled order this starts a new, empty draft with only this product.
    /// </summary>
    /// <response code="400">Validation failed (quantity below 0 or above 10 000).</response>
    /// <response code="404">`cycle.not_found`.</response>
    /// <response code="409">
    /// `order.no_organization` (set one up first), `order.cutoff_passed`, `order.locked`, `order_line.not_for_sale` (not on this week's price list),
    /// `order_line.invalid_quantity` (more than 3 decimals), `order_line.whole_units_only`, or `request.conflict`.
    /// </response>
    [HttpPut("cycles/{cycleId:guid}/lines/{productId:guid}")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDto>> SetLine(
        Guid cycleId, Guid productId, SetOrderLineRequest request, CancellationToken cancellationToken)
    {
        var order = await _orderService.SetLineAsync(cycleId, productId, request, cancellationToken);
        return Ok(order);
    }

    /// <summary>Changes when on delivery day the order arrives: Morning (6–10 am) or Afternoon (2–8 pm). Until the cut-off.</summary>
    /// <response code="400">Not a known slot.</response>
    /// <response code="403">`order.not_yours`.</response>
    /// <response code="404">`order.not_found`.</response>
    /// <response code="409">`order.cutoff_passed`, `order.locked` or `request.conflict`.</response>
    [HttpPut("{orderId:guid}/delivery-slot")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDto>> ChangeDeliverySlot(
        Guid orderId, ChangeDeliverySlotRequest request, CancellationToken cancellationToken)
    {
        var order = await _orderService.ChangeDeliverySlotAsync(orderId, request, cancellationToken);
        return Ok(order);
    }

    /// <summary>Cancels one of the caller's organization's orders. Setting a line again before the cut-off starts a new, empty draft.</summary>
    /// <response code="403">`order.not_yours`.</response>
    /// <response code="404">`order.not_found`.</response>
    /// <response code="409">`order.cutoff_passed`, `order.locked` or `request.conflict`.</response>
    [HttpPost("{orderId:guid}/cancel")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDto>> Cancel(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await _orderService.CancelAsync(orderId, cancellationToken);
        return Ok(order);
    }
}
