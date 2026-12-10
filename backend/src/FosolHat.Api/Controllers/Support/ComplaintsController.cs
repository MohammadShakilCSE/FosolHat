using FosolHat.Application.Common;
using FosolHat.Application.Support.Dtos;
using FosolHat.Application.Support.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Support;

/// <summary>
/// Buyers report problems with delivered products (within 24 hours, optionally with a photo) and follow what
/// happened. Everything is per organization: staff see their organization's complaints.
/// </summary>
[ApiController]
[Route("complaints")]
[Authorize(Roles = Roles.Buyer)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class ComplaintsController : ControllerBase
{
    private readonly IComplaintService _complaintService;

    public ComplaintsController(IComplaintService complaintService)
    {
        _complaintService = complaintService;
    }

    /// <summary>The organization's complaints, newest first.</summary>
    /// <response code="404">`complaint.no_organization`: no business or household set up yet.</response>
    [HttpGet]
    [ProducesResponseType<List<ComplaintDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<ComplaintDto>>> GetMine(CancellationToken cancellationToken)
    {
        var complaints = await _complaintService.GetMineAsync(cancellationToken);
        return Ok(complaints);
    }

    /// <summary>The organization's deliveries of the last 3 days, with their products and the complaint deadline.</summary>
    /// <response code="404">`complaint.no_organization`: no business or household set up yet.</response>
    [HttpGet("deliveries")]
    [ProducesResponseType<List<ComplaintDeliveryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<ComplaintDeliveryDto>>> GetDeliveries(CancellationToken cancellationToken)
    {
        var deliveries = await _complaintService.GetDeliveriesAsync(cancellationToken);
        return Ok(deliveries);
    }

    /// <summary>
    /// Reports a problem with a delivered product: multipart/form-data with the request fields and an optional
    /// photo (JPEG, PNG or WebP, at most 5 MB) in a field named "photo".
    /// </summary>
    /// <response code="400">A field missing or out of range, `complaint.photo_invalid` or `complaint.photo_too_large`.</response>
    /// <response code="403">`delivery.not_yours`.</response>
    /// <response code="404">`complaint.no_organization`, `delivery.not_found` or `delivery_line.not_found`.</response>
    /// <response code="409">
    /// `complaint.already_reported`, `complaint.window_closed`, `complaint.invalid_quantity`, `complaint.whole_units_only`,
    /// `complaint.description_required` or `complaint.description_too_long`.
    /// </response>
    [HttpPost]
    [Consumes("multipart/form-data")]
    // A little room above the photo limit for the rest of the form, so a 5 MB photo isn't cut off.
    [RequestSizeLimit(ImageFormat.MaxSizeInBytes + 100_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageFormat.MaxSizeInBytes + 100_000)]
    [ProducesResponseType<ComplaintDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ComplaintDto>> Create(
        [FromForm] CreateComplaintRequest request, IFormFile? photo, CancellationToken cancellationToken)
    {
        ComplaintDto complaint;
        if (photo == null)
        {
            complaint = await _complaintService.CreateAsync(request, null, cancellationToken);
        }
        else
        {
            await using var stream = photo.OpenReadStream();
            complaint = await _complaintService.CreateAsync(request, stream, cancellationToken);
        }

        return StatusCode(StatusCodes.Status201Created, complaint);
    }

    /// <summary>The photo of one of the organization's complaints.</summary>
    /// <response code="403">`complaint.not_yours`.</response>
    /// <response code="404">`complaint.no_organization`, `complaint.not_found` or `complaint.no_photo`.</response>
    [HttpGet("{complaintId:guid}/photo")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(Guid complaintId, CancellationToken cancellationToken)
    {
        var photo = await _complaintService.GetPhotoAsync(complaintId, cancellationToken);
        return File(photo.Content, photo.ContentType);
    }
}
