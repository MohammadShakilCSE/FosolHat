using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Supply;

/// <summary>
/// The farmers of every hub. Farmers have no login; ops (here) and hub agents (in the field app) keep their records.
/// </summary>
[ApiController]
[Route("admin/farmers")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminFarmersController : ControllerBase
{
    private readonly IFarmerService _farmerService;

    public AdminFarmersController(IFarmerService farmerService)
    {
        _farmerService = farmerService;
    }

    /// <summary>Farmers ordered by name, at most 500.</summary>
    /// <param name="hubId">Only this hub's farmers. Leave empty for all hubs.</param>
    /// <param name="search">Part of the name, village or phone number.</param>
    /// <param name="includeInactive">Also return farmers who no longer supply us. Default: false.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<FarmerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<FarmerDto>>> GetAll(
        [FromQuery] Guid? hubId, [FromQuery] string? search, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var farmers = await _farmerService.GetAllAsync(hubId, search, includeInactive, cancellationToken);
        return Ok(farmers);
    }

    /// <summary>One farmer.</summary>
    /// <response code="404">`farmer.not_found`.</response>
    [HttpGet("{farmerId:guid}")]
    [ProducesResponseType<FarmerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FarmerDto>> Get(Guid farmerId, CancellationToken cancellationToken)
    {
        var farmer = await _farmerService.GetAsync(farmerId, cancellationToken);
        return Ok(farmer);
    }

    /// <summary>Registers a farmer at an open hub.</summary>
    /// <response code="201">Created. The Location header points to the new farmer.</response>
    /// <response code="400">A field is missing or too long, or a number isn't a Bangladeshi mobile number.</response>
    /// <response code="404">`hub.not_found`.</response>
    /// <response code="409">`hub.inactive`, `farmer.phone_taken`.</response>
    [HttpPost]
    [ProducesResponseType<FarmerDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmerDto>> Create(SaveFarmerRequest request, CancellationToken cancellationToken)
    {
        var farmer = await _farmerService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { farmerId = farmer.Id }, farmer);
    }

    /// <summary>Changes a farmer's details. A different hub moves the farmer there (it must be open).</summary>
    /// <response code="400">A field is missing or too long, or a number isn't a Bangladeshi mobile number.</response>
    /// <response code="404">`farmer.not_found`, `hub.not_found`.</response>
    /// <response code="409">`hub.inactive`, `farmer.phone_taken`.</response>
    [HttpPut("{farmerId:guid}")]
    [ProducesResponseType<FarmerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmerDto>> Update(Guid farmerId, SaveFarmerRequest request, CancellationToken cancellationToken)
    {
        var farmer = await _farmerService.UpdateAsync(farmerId, request, cancellationToken);
        return Ok(farmer);
    }

    /// <summary>Marks the farmer as no longer supplying us. Farmers are never deleted.</summary>
    /// <response code="404">`farmer.not_found`.</response>
    [HttpPost("{farmerId:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid farmerId, CancellationToken cancellationToken)
    {
        await _farmerService.DeactivateAsync(farmerId, cancellationToken);
        return NoContent();
    }

    /// <summary>Marks the farmer as supplying again.</summary>
    /// <response code="404">`farmer.not_found`.</response>
    [HttpPost("{farmerId:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(Guid farmerId, CancellationToken cancellationToken)
    {
        await _farmerService.ActivateAsync(farmerId, cancellationToken);
        return NoContent();
    }

    /// <summary>The products that can be chosen as a farmer's crops: every active product, ordered by English name.</summary>
    [HttpGet("crop-products")]
    [ProducesResponseType<List<CropProductDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CropProductDto>>> GetCropProducts(CancellationToken cancellationToken)
    {
        var products = await _farmerService.GetCropProductsAsync(cancellationToken);
        return Ok(products);
    }

    /// <summary>
    /// Adds a crop to the farmer, or changes how much they can usually bring in a week. Returns the farmer.
    /// </summary>
    /// <response code="400">Weekly quantity below 0.001 or above 100 000.</response>
    /// <response code="404">`farmer.not_found`, `product.not_found` (missing or inactive).</response>
    /// <response code="409">`farmer.too_many_crops` (30), `farmer_crop.invalid_quantity`, `farmer_crop.whole_units_only`.</response>
    [HttpPut("{farmerId:guid}/crops/{productId:guid}")]
    [ProducesResponseType<FarmerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmerDto>> SetCrop(
        Guid farmerId, Guid productId, SaveFarmerCropRequest request, CancellationToken cancellationToken)
    {
        var farmer = await _farmerService.SetCropAsync(farmerId, productId, request, cancellationToken);
        return Ok(farmer);
    }

    /// <summary>Removes a crop the farmer no longer grows. Returns the farmer.</summary>
    /// <response code="404">`farmer.not_found`.</response>
    /// <response code="409">`farmer_crop.not_found`.</response>
    [HttpDelete("{farmerId:guid}/crops/{productId:guid}")]
    [ProducesResponseType<FarmerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmerDto>> RemoveCrop(Guid farmerId, Guid productId, CancellationToken cancellationToken)
    {
        var farmer = await _farmerService.RemoveCropAsync(farmerId, productId, cancellationToken);
        return Ok(farmer);
    }
}
