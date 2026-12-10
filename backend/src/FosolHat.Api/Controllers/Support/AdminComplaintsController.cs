using FosolHat.Application.Common;
using FosolHat.Application.Support.Dtos;
using FosolHat.Application.Support.Services;
using FosolHat.Domain.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Support;

/// <summary>
/// Ops handle buyers' complaints: look at the photo, then credit money back to the wallet or reject with a note.
/// Money books the credit and Notifications tells the buyer, both within a minute.
/// </summary>
[ApiController]
[Route("admin/complaints")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminComplaintsController : ControllerBase
{
    private readonly IAdminComplaintService _complaintService;

    public AdminComplaintsController(IAdminComplaintService complaintService)
    {
        _complaintService = complaintService;
    }

    /// <summary>Complaints, at most 200: open ones oldest first, others newest first.</summary>
    /// <param name="status">Only Open, Credited or Rejected complaints.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<ComplaintDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ComplaintDto>>> GetAll([FromQuery] ComplaintStatus? status, CancellationToken cancellationToken)
    {
        var complaints = await _complaintService.GetAllAsync(status, cancellationToken);
        return Ok(complaints);
    }

    /// <summary>The complaint's photo.</summary>
    /// <response code="404">`complaint.not_found` or `complaint.no_photo`.</response>
    [HttpGet("{complaintId:guid}/photo")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(Guid complaintId, CancellationToken cancellationToken)
    {
        var photo = await _complaintService.GetPhotoAsync(complaintId, cancellationToken);
        return File(photo.Content, photo.ContentType);
    }

    /// <summary>Credits money back to the buyer's wallet. Returns the complaint.</summary>
    /// <response code="400">Amount missing or out of range, or note too long.</response>
    /// <response code="404">`complaint.not_found`.</response>
    /// <response code="409">`complaint.already_resolved`, `complaint.invalid_credit` (above the claimed amount), or `request.conflict`.</response>
    [HttpPost("{complaintId:guid}/credit")]
    [ProducesResponseType<ComplaintDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ComplaintDto>> Credit(
        Guid complaintId, CreditComplaintRequest request, CancellationToken cancellationToken)
    {
        var complaint = await _complaintService.CreditAsync(complaintId, request, cancellationToken);
        return Ok(complaint);
    }

    /// <summary>Rejects the complaint with a note the buyer sees. Returns the complaint.</summary>
    /// <response code="400">Note missing, shorter than 2 or longer than 500 characters.</response>
    /// <response code="404">`complaint.not_found`.</response>
    /// <response code="409">`complaint.already_resolved` or `request.conflict`.</response>
    [HttpPost("{complaintId:guid}/reject")]
    [ProducesResponseType<ComplaintDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ComplaintDto>> Reject(
        Guid complaintId, RejectComplaintRequest request, CancellationToken cancellationToken)
    {
        var complaint = await _complaintService.RejectAsync(complaintId, request, cancellationToken);
        return Ok(complaint);
    }
}
