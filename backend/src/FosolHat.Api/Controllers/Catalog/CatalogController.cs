using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Catalog.Services;
using FosolHat.Domain.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using FosolHat.Domain.Common;

namespace FosolHat.Api.Controllers.Catalog;

/// <summary>The public catalogue for the buyer website and apps.</summary>
[ApiController]
[Route("catalog")]
public class CatalogController : ControllerBase
{
    private readonly ICatalogService _catalogService;

    public CatalogController(ICatalogService catalogService)
    {
        _catalogService = catalogService;
    }

    /// <summary>
    /// What buyers can see: categories in their sort order, each with its active products. No login needed.
    /// Give `cycleId` (from `/cycles/current`) to get this week's prices: then only the products on the cycle's published
    /// price list for the market are returned, with `buyerPrice`, and the list is empty until a price list is published.
    /// Without `cycleId`, every active product is returned without a price.
    /// </summary>
    /// <param name="cycleId">The cycle (week) to show prices for. Leave empty for the product list without prices.</param>
    /// <param name="market">Which market's prices: Dhaka (default) or HubLocal. Only used with `cycleId`.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<List<CatalogCategoryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<CatalogCategoryDto>>> Get(
        [FromQuery] Guid? cycleId,
        CancellationToken cancellationToken,
        [FromQuery] Market market = Market.Dhaka)
    {
        var catalog = await _catalogService.GetCatalogAsync(cycleId, market, cancellationToken);
        return Ok(catalog);
    }
}