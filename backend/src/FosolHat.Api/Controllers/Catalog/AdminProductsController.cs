using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Catalog.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Catalog;

/// <summary>
/// Admin endpoints for the product master list (what Fosol Hat can sell).
/// Weekly prices are not here; they will belong to price lists per cycle.
/// </summary>
[ApiController]
[Route("admin/products")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminProductsController : ControllerBase
{
    private readonly IProductService _productService;

    public AdminProductsController(IProductService productService)
    {
        _productService = productService;
    }

    /// <summary>Lists products, ordered by English name.</summary>
    /// <param name="categoryId">Only products in this category. Leave empty for all categories.</param>
    /// <param name="includeInactive">Also return deactivated products. Default: false.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<ProductDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ProductDto>>> GetAll(
        [FromQuery] Guid? categoryId,
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        var products = await _productService.GetAllAsync(categoryId, includeInactive, cancellationToken);
        return Ok(products);
    }

    /// <summary>Gets one product, active or not.</summary>
    /// <response code="404">`product.not_found`: no product with this id.</response>
    [HttpGet("{productId:guid}")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> Get(Guid productId, CancellationToken cancellationToken)
    {
        var product = await _productService.GetAsync(productId, cancellationToken);
        return Ok(product);
    }

    /// <summary>Creates a product. New products are active.</summary>
    /// <response code="201">Created. The Location header points to the new product.</response>
    /// <response code="400">A name is missing or too long, or the unit is not Kg, Piece or Dozen.</response>
    /// <response code="404">`category.not_found`: the category does not exist.</response>
    [HttpPost]
    [ProducesResponseType<ProductDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> Create(SaveProductRequest request, CancellationToken cancellationToken)
    {
        var product = await _productService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { productId = product.Id }, product);
    }

    /// <summary>Changes a product's names, category or unit.</summary>
    /// <response code="400">A name is missing or too long, or the unit is not Kg, Piece or Dozen.</response>
    /// <response code="404">`product.not_found` or `category.not_found`.</response>
    [HttpPut("{productId:guid}")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> Update(Guid productId, SaveProductRequest request, CancellationToken cancellationToken)
    {
        var product = await _productService.UpdateAsync(productId, request, cancellationToken);
        return Ok(product);
    }

    /// <summary>Hides a product from buyers. Products are never deleted, because old orders still point to them.</summary>
    /// <response code="404">`product.not_found`: no product with this id.</response>
    [HttpPost("{productId:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid productId, CancellationToken cancellationToken)
    {
        await _productService.DeactivateAsync(productId, cancellationToken);
        return NoContent();
    }

    /// <summary>Makes a deactivated product available again.</summary>
    /// <response code="404">`product.not_found`: no product with this id.</response>
    [HttpPost("{productId:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(Guid productId, CancellationToken cancellationToken)
    {
        await _productService.ActivateAsync(productId, cancellationToken);
        return NoContent();
    }
}
