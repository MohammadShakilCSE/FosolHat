using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Supply;

/// <summary>
/// The field app for hub agents: their hub, its farmers, this week's allocations and the harvest.
/// Every endpoint answers 403 `field.no_hub`
/// while the agent hasn't been added to a hub.
/// </summary>
[ApiController]
[Route("field")]
[Authorize(Roles = Roles.HubAgent)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class FieldController : ControllerBase
{
    private readonly IFieldService _fieldService;

    public FieldController(IFieldService fieldService)
    {
        _fieldService = fieldService;
    }

    /// <summary>The hub the agent works at.</summary>
    /// <response code="403">`field.no_hub`, or not a hub agent.</response>
    [HttpGet("hub")]
    [ProducesResponseType<HubDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<HubDto>> GetMyHub(CancellationToken cancellationToken)
    {
        var hub = await _fieldService.GetMyHubAsync(cancellationToken);
        return Ok(hub);
    }

    /// <summary>The hub's farmers (also those who no longer supply us), ordered by name.</summary>
    /// <param name="search">Part of the name, village or phone number.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    /// <response code="403">`field.no_hub`, or not a hub agent.</response>
    [HttpGet("farmers")]
    [ProducesResponseType<List<FarmerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<FarmerDto>>> GetMyFarmers([FromQuery] string? search, CancellationToken cancellationToken)
    {
        var farmers = await _fieldService.GetMyFarmersAsync(search, cancellationToken);
        return Ok(farmers);
    }

    /// <summary>Registers a farmer at the agent's hub.</summary>
    /// <response code="201">Created.</response>
    /// <response code="400">A field is missing or too long, or a number isn't a Bangladeshi mobile number.</response>
    /// <response code="403">`field.no_hub`, or not a hub agent.</response>
    /// <response code="409">`hub.inactive`, `farmer.phone_taken`.</response>
    [HttpPost("farmers")]
    [ProducesResponseType<FarmerDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmerDto>> RegisterFarmer(SaveFieldFarmerRequest request, CancellationToken cancellationToken)
    {
        var farmer = await _fieldService.RegisterFarmerAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, farmer);
    }

    /// <summary>Changes a farmer of the agent's hub.</summary>
    /// <response code="400">A field is missing or too long, or a number isn't a Bangladeshi mobile number.</response>
    /// <response code="403">`field.no_hub`, `farmer.not_in_your_hub`, or not a hub agent.</response>
    /// <response code="404">`farmer.not_found`.</response>
    /// <response code="409">`farmer.phone_taken`.</response>
    [HttpPut("farmers/{farmerId:guid}")]
    [ProducesResponseType<FarmerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmerDto>> UpdateFarmer(Guid farmerId, SaveFieldFarmerRequest request, CancellationToken cancellationToken)
    {
        var farmer = await _fieldService.UpdateFarmerAsync(farmerId, request, cancellationToken);
        return Ok(farmer);
    }

    /// <summary>
    /// The hub's allocations for a cycle, with the harvest so far. Without `cycleId`: the week of the hub's most recently
    /// planned allocation (an empty list if nothing was planned yet).
    /// </summary>
    /// <param name="cycleId">The cycle (week). Leave empty for the latest.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    /// <response code="403">`field.no_hub`, or not a hub agent.</response>
    [HttpGet("allocations")]
    [ProducesResponseType<List<AllocationDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<AllocationDto>>> GetMyAllocations([FromQuery] Guid? cycleId, CancellationToken cancellationToken)
    {
        var allocations = await _fieldService.GetMyAllocationsAsync(cycleId, cancellationToken);
        return Ok(allocations);
    }

    /// <summary>
    /// Logs one weighing: quantity and grade. To correct an earlier log, send `replacesHarvestLogId`; logs are never
    /// changed or deleted. The `id` is created by the app, so sending the same log twice is harmless. Returns the allocation.
    /// </summary>
    /// <response code="400">`harvest_log.id_required`, quantity below 0 or above 100 000, unknown grade, note too long.</response>
    /// <response code="403">`field.no_hub`, `allocation.not_in_your_hub`, or not a hub agent.</response>
    /// <response code="404">`allocation.not_found`.</response>
    /// <response code="409">
    /// `harvest_log.invalid_quantity`, `harvest_log.whole_units_only`, `harvest_log.not_found` (the log to correct),
    /// `harvest_log.already_replaced`, `harvest_log.id_taken`, `request.conflict`.
    /// </response>
    [HttpPost("allocations/{allocationId:guid}/harvest-logs")]
    [ProducesResponseType<AllocationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AllocationDto>> LogHarvest(Guid allocationId, LogHarvestRequest request, CancellationToken cancellationToken)
    {
        var allocation = await _fieldService.LogHarvestAsync(allocationId, request, cancellationToken);
        return Ok(allocation);
    }

    /// <summary>
    /// Adds a photo of the weighed produce to a weighing, or replaces it: multipart/form-data with the image (JPEG, PNG or
    /// WebP, at most 5 MB) in a field named "photo". Returns the allocation.
    /// </summary>
    /// <response code="400">No photo, `harvest_log.photo_invalid` or `harvest_log.photo_too_large`.</response>
    /// <response code="403">`field.no_hub`, `allocation.not_in_your_hub`, or not a hub agent.</response>
    /// <response code="404">`allocation.not_found`.</response>
    /// <response code="409">`harvest_log.not_found`, `harvest_log.already_replaced` (a correction replaced this weighing).</response>
    [HttpPost("allocations/{allocationId:guid}/harvest-logs/{harvestLogId:guid}/photo")]
    [Consumes("multipart/form-data")]
    // A little room above the photo limit for the form itself, so a 5 MB photo isn't cut off.
    [RequestSizeLimit(ImageFormat.MaxSizeInBytes + 100_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageFormat.MaxSizeInBytes + 100_000)]
    [ProducesResponseType<AllocationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AllocationDto>> AddHarvestPhoto(
        Guid allocationId, Guid harvestLogId, IFormFile photo, CancellationToken cancellationToken)
    {
        await using var stream = photo.OpenReadStream();
        var allocation = await _fieldService.AddHarvestPhotoAsync(allocationId, harvestLogId, stream, cancellationToken);
        return Ok(allocation);
    }

    /// <summary>The photo of a weighing at the agent's hub.</summary>
    /// <response code="403">`field.no_hub`, `allocation.not_in_your_hub`, or not a hub agent.</response>
    /// <response code="404">`allocation.not_found`, `harvest_log.not_found` or `harvest_log.no_photo`.</response>
    [HttpGet("allocations/{allocationId:guid}/harvest-logs/{harvestLogId:guid}/photo")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetHarvestPhoto(Guid allocationId, Guid harvestLogId, CancellationToken cancellationToken)
    {
        var photo = await _fieldService.GetHarvestPhotoAsync(allocationId, harvestLogId, cancellationToken);
        return File(photo.Content, photo.ContentType);
    }

    /// <summary>The products that can be chosen as a farmer's crops: every active product, ordered by English name.</summary>
    [HttpGet("farmers/crop-products")]
    [ProducesResponseType<List<CropProductDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CropProductDto>>> GetCropProducts(CancellationToken cancellationToken)
    {
        var products = await _fieldService.GetCropProductsAsync(cancellationToken);
        return Ok(products);
    }

    /// <summary>
    /// Adds a crop to the farmer, or changes how much they can usually bring in a week. Returns the farmer.
    /// </summary>
    /// <response code="400">Weekly quantity below 0.001 or above 100 000.</response>
    /// <response code="403">`field.no_hub`, `farmer.not_in_your_hub`, or not a hub agent.</response>
    /// <response code="404">`farmer.not_found`, `product.not_found` (missing or inactive).</response>
    /// <response code="409">`farmer.too_many_crops` (30), `farmer_crop.invalid_quantity`, `farmer_crop.whole_units_only`.</response>
    [HttpPut("farmers/{farmerId:guid}/crops/{productId:guid}")]
    [ProducesResponseType<FarmerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmerDto>> SetCrop(
        Guid farmerId, Guid productId, SaveFarmerCropRequest request, CancellationToken cancellationToken)
    {
        var farmer = await _fieldService.SetCropAsync(farmerId, productId, request, cancellationToken);
        return Ok(farmer);
    }

    /// <summary>Removes a crop the farmer no longer grows. Returns the farmer.</summary>
    /// <response code="403">`field.no_hub`, `farmer.not_in_your_hub`, or not a hub agent.</response>
    /// <response code="404">`farmer.not_found`.</response>
    /// <response code="409">`farmer_crop.not_found`.</response>
    [HttpDelete("farmers/{farmerId:guid}/crops/{productId:guid}")]
    [ProducesResponseType<FarmerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmerDto>> RemoveCrop(Guid farmerId, Guid productId, CancellationToken cancellationToken)
    {
        var farmer = await _fieldService.RemoveCropAsync(farmerId, productId, cancellationToken);
        return Ok(farmer);
    }
}
