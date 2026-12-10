using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Support;

namespace FosolHat.Application.Support.Dtos;

/// <summary>A complaint, for the buyer and for ops.</summary>
/// <param name="Id">Complaint id.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="OrganizationName">Its name (ops only; null for the buyer's own list or if it no longer exists).</param>
/// <param name="DeliveryId">The delivery.</param>
/// <param name="DeliveredAt">When the delivery was handed over (UTC).</param>
/// <param name="ProductId">The product.</param>
/// <param name="ProductNameBn">Name in Bangla.</param>
/// <param name="ProductNameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Reason">BadQuality, Damaged, ShortWeight or Other.</param>
/// <param name="Quantity">How much was bad.</param>
/// <param name="ClaimedAmount">What that cost the buyer (BDT): the most that can be credited.</param>
/// <param name="Description">The buyer's words, or null.</param>
/// <param name="HasPhoto">True when a photo was attached (load it from the photo endpoint).</param>
/// <param name="Status">Open, Credited or Rejected.</param>
/// <param name="CreditAmount">The money given back (BDT), or null.</param>
/// <param name="ResolutionNote">Ops' note to the buyer, or null.</param>
/// <param name="CreatedAt">When it was reported (UTC).</param>
/// <param name="ResolvedAt">When ops decided (UTC), or null.</param>
public record ComplaintDto(
    Guid Id,
    Guid OrganizationId,
    string? OrganizationName,
    Guid DeliveryId,
    DateTimeOffset DeliveredAt,
    Guid ProductId,
    string ProductNameBn,
    string ProductNameEn,
    string Unit,
    ComplaintReason Reason,
    decimal Quantity,
    decimal ClaimedAmount,
    string? Description,
    bool HasPhoto,
    ComplaintStatus Status,
    decimal? CreditAmount,
    string? ResolutionNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt)
{
    public static ComplaintDto From(Complaint complaint, string? organizationName)
    {
        return new ComplaintDto(
            complaint.Id,
            complaint.OrganizationId,
            organizationName,
            complaint.DeliveryId,
            complaint.DeliveredAt,
            complaint.ProductId,
            complaint.ProductNameBn,
            complaint.ProductNameEn,
            complaint.Unit,
            complaint.Reason,
            complaint.Quantity,
            complaint.ClaimedAmount,
            complaint.Description,
            complaint.PhotoFileName != null,
            complaint.Status,
            complaint.CreditAmount,
            complaint.ResolutionNote,
            complaint.CreatedAt,
            complaint.ResolvedAt);
    }
}

/// <summary>A recent delivery the buyer can complain about.</summary>
/// <param name="DeliveryId">Delivery id.</param>
/// <param name="DeliveredAt">When it was handed over (UTC).</param>
/// <param name="ComplaintDeadline">Until when problems can be reported (UTC).</param>
/// <param name="CanComplain">True while the deadline has not passed.</param>
/// <param name="Lines">The delivered products.</param>
public record ComplaintDeliveryDto(
    Guid DeliveryId,
    DateTimeOffset DeliveredAt,
    DateTimeOffset ComplaintDeadline,
    bool CanComplain,
    List<ComplaintDeliveryLineDto> Lines);

/// <summary>One delivered product.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="ProductNameBn">Name in Bangla.</param>
/// <param name="ProductNameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="AcceptedQuantity">What was accepted at the door.</param>
/// <param name="UnitPrice">Price per unit (BDT).</param>
/// <param name="AlreadyReported">True when a complaint about this product already exists.</param>
public record ComplaintDeliveryLineDto(
    Guid ProductId,
    string ProductNameBn,
    string ProductNameEn,
    string Unit,
    decimal AcceptedQuantity,
    decimal UnitPrice,
    bool AlreadyReported);

/// <summary>
/// Reports a problem with a delivered product: multipart/form-data, with an optional photo in a field named "photo".
/// </summary>
/// <param name="DeliveryId">The delivery.</param>
/// <param name="ProductId">The product in it.</param>
/// <param name="Reason">BadQuality, Damaged, ShortWeight or Other.</param>
/// <param name="Quantity">How much was bad.</param>
/// <param name="Description">What happened; required for Other (up to 500 characters).</param>
public record CreateComplaintRequest(
    [Required] Guid DeliveryId,
    [Required] Guid ProductId,
    [Required][EnumDataType(typeof(ComplaintReason))] ComplaintReason Reason,
    [Required][Range(0.001, 100_000)] decimal Quantity,
    [StringLength(Complaint.MaxDescriptionLength)] string? Description);

/// <summary>Gives money back to the buyer's wallet.</summary>
/// <param name="Amount">BDT, above 0 and at most the claimed amount.</param>
/// <param name="Note">Optional note to the buyer.</param>
public record CreditComplaintRequest(
    [Required][Range(0.01, 10_000_000)] decimal Amount,
    [StringLength(Complaint.MaxNoteLength)] string? Note);

/// <summary>Turns a complaint down.</summary>
/// <param name="Note">Why, shown to the buyer (2–500 characters).</param>
public record RejectComplaintRequest([Required][StringLength(Complaint.MaxNoteLength, MinimumLength = 2)] string Note);

/// <summary>A complaint photo's bytes and type.</summary>
/// <param name="Content">The image.</param>
/// <param name="ContentType">"image/jpeg", "image/png" or "image/webp".</param>
public record ComplaintPhoto(byte[] Content, string ContentType);
