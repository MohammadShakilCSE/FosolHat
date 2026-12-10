using FosolHat.Application.Support.Dtos;
using FosolHat.Domain.Support;

namespace FosolHat.Application.Support.Services;

/// <summary>What ops do with complaints.</summary>
public interface IAdminComplaintService
{
    /// <summary>Complaints, optionally one status: open ones oldest first, others newest first. At most 200.</summary>
    Task<List<ComplaintDto>> GetAllAsync(ComplaintStatus? status, CancellationToken cancellationToken);

    /// <summary>
    /// Credits money back to the buyer's wallet (Money books it within a minute). Throws NotFoundException
    /// (complaint.not_found) or BusinessRuleException (complaint.already_resolved, complaint.invalid_credit).
    /// </summary>
    Task<ComplaintDto> CreditAsync(Guid complaintId, CreditComplaintRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Rejects the complaint with a note to the buyer. Throws NotFoundException (complaint.not_found) or
    /// BusinessRuleException (complaint.already_resolved, complaint.note_required).
    /// </summary>
    Task<ComplaintDto> RejectAsync(Guid complaintId, RejectComplaintRequest request, CancellationToken cancellationToken);

    /// <summary>The complaint's photo. Throws NotFoundException (complaint.not_found, complaint.no_photo).</summary>
    Task<ComplaintPhoto> GetPhotoAsync(Guid complaintId, CancellationToken cancellationToken);
}
