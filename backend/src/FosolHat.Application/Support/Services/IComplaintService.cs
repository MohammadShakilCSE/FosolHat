using FosolHat.Application.Support.Dtos;

namespace FosolHat.Application.Support.Services;

/// <summary>What buyers do: see what they can complain about, report problems, follow their complaints.</summary>
public interface IComplaintService
{
    /// <summary>
    /// The organization's deliveries of the last 3 days, newest first, with a deadline for complaints.
    /// Throws NotFoundException (complaint.no_organization).
    /// </summary>
    Task<List<ComplaintDeliveryDto>> GetDeliveriesAsync(CancellationToken cancellationToken);

    /// <summary>The organization's complaints, newest first. Throws NotFoundException (complaint.no_organization).</summary>
    Task<List<ComplaintDto>> GetMineAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Reports a problem, with an optional photo. Throws NotFoundException (complaint.no_organization,
    /// delivery.not_found, delivery_line.not_found), ForbiddenException (delivery.not_yours),
    /// BadRequestException (complaint.photo_invalid, complaint.photo_too_large) or BusinessRuleException
    /// (complaint.already_reported, complaint.window_closed, complaint.invalid_quantity, complaint.whole_units_only,
    /// complaint.description_required, complaint.description_too_long).
    /// </summary>
    Task<ComplaintDto> CreateAsync(CreateComplaintRequest request, Stream? photo, CancellationToken cancellationToken);

    /// <summary>
    /// The photo of one of the organization's complaints. Throws NotFoundException (complaint.not_found,
    /// complaint.no_photo) or ForbiddenException (complaint.not_yours).
    /// </summary>
    Task<ComplaintPhoto> GetPhotoAsync(Guid complaintId, CancellationToken cancellationToken);
}
