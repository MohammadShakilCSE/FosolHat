using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Catalog.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Catalog;

/// <summary>
/// Admin endpoints for product categories (e.g. Vegetables, Fruits, Eggs).
/// Used by the Fosol Hat team in the admin app.
/// </summary>
[ApiController]
[Route("admin/categories")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminCategoriesController : ControllerBase
{
    private readonly ICategoryService _categoryService;

    public AdminCategoriesController(ICategoryService categoryService)
    {
        _categoryService = categoryService;
    }

    /// <summary>Lists all categories, ordered by sort order and then English name.</summary>
    [HttpGet]
    [ProducesResponseType<List<CategoryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CategoryDto>>> GetAll(CancellationToken cancellationToken)
    {
        var categories = await _categoryService.GetAllAsync(cancellationToken);
        return Ok(categories);
    }

    /// <summary>Gets one category.</summary>
    /// <response code="404">`category.not_found`: no category with this id.</response>
    [HttpGet("{categoryId:guid}")]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryDto>> Get(Guid categoryId, CancellationToken cancellationToken)
    {
        var category = await _categoryService.GetAsync(categoryId, cancellationToken);
        return Ok(category);
    }

    /// <summary>Creates a category.</summary>
    /// <response code="201">Created. The Location header points to the new category.</response>
    /// <response code="400">A name is missing or too long, or the sort order is out of range.</response>
    /// <response code="409">`category.name_taken`: another category already has this English name (case-insensitive).</response>
    [HttpPost]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDto>> Create(SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await _categoryService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { categoryId = category.Id }, category);
    }

    /// <summary>Renames a category or changes its sort order.</summary>
    /// <response code="400">A name is missing or too long, or the sort order is out of range.</response>
    /// <response code="404">`category.not_found`: no category with this id.</response>
    /// <response code="409">`category.name_taken`: another category already has this English name.</response>
    [HttpPut("{categoryId:guid}")]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDto>> Update(Guid categoryId, SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await _categoryService.UpdateAsync(categoryId, request, cancellationToken);
        return Ok(category);
    }
}
