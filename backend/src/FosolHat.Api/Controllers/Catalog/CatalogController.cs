using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Catalog.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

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
    /// Everything buyers can see: categories in their sort order, each with its active products.
    /// No login needed. Prices will be added with the weekly price lists.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<List<CatalogCategoryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CatalogCategoryDto>>> Get(CancellationToken cancellationToken)
    {
        var catalog = await _catalogService.GetCatalogAsync(cancellationToken);
        return Ok(catalog);
    }
}