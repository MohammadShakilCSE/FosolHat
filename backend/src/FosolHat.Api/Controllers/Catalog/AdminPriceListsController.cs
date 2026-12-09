using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Catalog.Services;
using FosolHat.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Catalog;

/// <summary>
/// Weekly price lists: one per cycle and market. Create a draft (optionally copied from last week), set each product's
/// farmer and buyer price, then publish. Published prices are final. Nothing can change after the cycle's cut-off.
/// </summary>
[ApiController]
[Route("admin/price-lists")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminPriceListsController : ControllerBase
{
    private readonly IPriceListService _priceListService;

    public AdminPriceListsController(IPriceListService priceListService)
    {
        _priceListService = priceListService;
    }

    /// <summary>Lists price lists (without their prices), newest first, at most 200.</summary>
    /// <param name="cycleId">Only this cycle's price lists. Leave empty for all.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<PriceListSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<PriceListSummaryDto>>> GetAll([FromQuery] Guid? cycleId, CancellationToken cancellationToken)
    {
        var priceLists = await _priceListService.GetAllAsync(cycleId, cancellationToken);
        return Ok(priceLists);
    }

    /// <summary>Gets one price list with all its prices, ordered by product name.</summary>
    /// <response code="404">`price_list.not_found`.</response>
    [HttpGet("{priceListId:guid}")]
    [ProducesResponseType<PriceListDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PriceListDto>> Get(Guid priceListId, CancellationToken cancellationToken)
    {
        var priceList = await _priceListService.GetAsync(priceListId, cancellationToken);
        return Ok(priceList);
    }

    /// <summary>
    /// Creates a draft price list for a cycle that is still accepting orders. Give `copyFromPriceListId` to start from
    /// another list's prices (e.g. last week's); products that are no longer active are left out.
    /// </summary>
    /// <response code="400">Validation failed (unknown market).</response>
    /// <response code="404">`cycle.not_found`, or `price_list.not_found` (the list to copy from).</response>
    /// <response code="409">`price_list.cycle_closed` (past the cut-off) or `price_list.already_exists` (this cycle and market).</response>
    [HttpPost]
    [ProducesResponseType<PriceListDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PriceListDto>> Create(CreatePriceListRequest request, CancellationToken cancellationToken)
    {
        var priceList = await _priceListService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { priceListId = priceList.Id }, priceList);
    }

    /// <summary>Adds a product to a draft price list, or changes its prices. Returns the whole list.</summary>
    /// <response code="400">Validation failed (price not above 0, premium outside 0–100).</response>
    /// <response code="404">`price_list.not_found`, `product.not_found` or `cycle.not_found`.</response>
    /// <response code="409">
    /// `price_list.already_published`, `price_list.cycle_closed`, `price_list.product_inactive`, `price_item.invalid_price`
    /// (more than 2 decimals), `price_item.buyer_below_farmer`, `price_item.invalid_premium`, or `request.conflict`.
    /// </response>
    [HttpPut("{priceListId:guid}/items/{productId:guid}")]
    [ProducesResponseType<PriceListDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PriceListDto>> SetItem(
        Guid priceListId, Guid productId, SetPriceItemRequest request, CancellationToken cancellationToken)
    {
        var priceList = await _priceListService.SetItemAsync(priceListId, productId, request, cancellationToken);
        return Ok(priceList);
    }

    /// <summary>Takes a product off a draft price list (safe if it isn't on it). Returns the whole list.</summary>
    /// <response code="404">`price_list.not_found` or `cycle.not_found`.</response>
    /// <response code="409">`price_list.already_published`, `price_list.cycle_closed` or `request.conflict`.</response>
    [HttpDelete("{priceListId:guid}/items/{productId:guid}")]
    [ProducesResponseType<PriceListDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PriceListDto>> RemoveItem(Guid priceListId, Guid productId, CancellationToken cancellationToken)
    {
        var priceList = await _priceListService.RemoveItemAsync(priceListId, productId, cancellationToken);
        return Ok(priceList);
    }

    /// <summary>Publishes a draft: buyers see its prices from now on, and they can no longer change.</summary>
    /// <response code="404">`price_list.not_found` or `cycle.not_found`.</response>
    /// <response code="409">`price_list.empty`, `price_list.already_published`, `price_list.cycle_closed` or `request.conflict`.</response>
    [HttpPost("{priceListId:guid}/publish")]
    [ProducesResponseType<PriceListDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PriceListDto>> Publish(Guid priceListId, CancellationToken cancellationToken)
    {
        var priceList = await _priceListService.PublishAsync(priceListId, cancellationToken);
        return Ok(priceList);
    }
}
