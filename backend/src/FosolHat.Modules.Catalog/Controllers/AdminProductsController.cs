using FosolHat.Modules.Catalog.Dtos;
using FosolHat.Modules.Catalog.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Modules.Catalog.Controllers;

[ApiController]
[Route("admin/products")]
public class AdminProductsController : ControllerBase
{
    private readonly IProductService _productService;

    public AdminProductsController(IProductService productService)
    {
        _productService = productService;
    }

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

    [HttpGet("{productId:guid}")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> Get(Guid productId, CancellationToken cancellationToken)
    {
        var product = await _productService.GetAsync(productId, cancellationToken);
        return Ok(product);
    }

    [HttpPost]
    [ProducesResponseType<ProductDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> Create(SaveProductRequest request, CancellationToken cancellationToken)
    {
        var product = await _productService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { productId = product.Id }, product);
    }

    [HttpPut("{productId:guid}")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> Update(Guid productId, SaveProductRequest request, CancellationToken cancellationToken)
    {
        var product = await _productService.UpdateAsync(productId, request, cancellationToken);
        return Ok(product);
    }

    [HttpPost("{productId:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid productId, CancellationToken cancellationToken)
    {
        await _productService.DeactivateAsync(productId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{productId:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(Guid productId, CancellationToken cancellationToken)
    {
        await _productService.ActivateAsync(productId, cancellationToken);
        return NoContent();
    }
}
