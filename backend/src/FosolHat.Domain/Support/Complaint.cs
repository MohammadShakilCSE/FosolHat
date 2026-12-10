using FosolHat.Domain.Common;

namespace FosolHat.Domain.Support;

/// <summary>
/// A buyer's report that a delivered product was not right, with an optional photo. Buyers can complain up to
/// <see cref="Window"/> after the delivery. Ops then credit money back to the buyer's wallet, or reject it.
/// One complaint per product per delivery.
/// </summary>
public class Complaint : Entity
{
    /// <summary>How long after delivery a buyer can still complain.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(24);

    public const int MaxDescriptionLength = 500;
    public const int MaxNoteLength = 500;

    /// <summary>Opens a complaint.</summary>
    /// <param name="product">The delivered product, from Fulfillment.</param>
    /// <param name="reason">What was wrong.</param>
    /// <param name="quantity">How much of it was bad (at most what was accepted).</param>
    /// <param name="description">The buyer's words; required for <see cref="ComplaintReason.Other"/>.</param>
    /// <param name="createdByUserId">The buyer user who reported it.</param>
    /// <param name="now">The current time (UTC).</param>
    public Complaint(
        ComplaintProduct product,
        ComplaintReason reason,
        decimal quantity,
        string? description,
        Guid createdByUserId,
        DateTimeOffset now)
    {
        if (now > product.DeliveredAt + Window)
        {
            throw new BusinessRuleException(
                "complaint.window_closed", "Problems must be reported within 24 hours of the delivery.");
        }

        if (quantity <= 0 || quantity > product.AcceptedQuantity || decimal.Round(quantity, 3) != quantity)
        {
            throw new BusinessRuleException(
                "complaint.invalid_quantity", "The quantity must be above 0 and at most what you accepted at delivery.");
        }

        // Pieces and dozens can only be bad in whole numbers.
        if (product.Unit != "Kg" && decimal.Truncate(quantity) != quantity)
        {
            throw new BusinessRuleException("complaint.whole_units_only", "This product is counted in whole pieces or dozens.");
        }

        var cleanDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (cleanDescription != null && cleanDescription.Length > MaxDescriptionLength)
        {
            throw new BusinessRuleException(
                "complaint.description_too_long", $"The description can be at most {MaxDescriptionLength} characters.");
        }
        if (reason == ComplaintReason.Other && cleanDescription == null)
        {
            throw new BusinessRuleException("complaint.description_required", "Say what was wrong.");
        }

        OrganizationId = product.OrganizationId;
        DeliveryId = product.DeliveryId;
        OrderId = product.OrderId;
        ProductId = product.ProductId;
        ProductNameBn = product.ProductNameBn;
        ProductNameEn = product.ProductNameEn;
        Unit = product.Unit;
        UnitPrice = product.UnitPrice;
        DeliveredAt = product.DeliveredAt;
        Reason = reason;
        Quantity = quantity;
        Description = cleanDescription;
        Status = ComplaintStatus.Open;
        CreatedByUserId = createdByUserId;
        CreatedAt = now;
    }

    // For EF Core.
    private Complaint()
    {
        ProductNameBn = null!;
        ProductNameEn = null!;
        Unit = null!;
    }

    /// <summary>The buyer organization.</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>The delivery (Fulfillment) and its order (Ordering).</summary>
    public Guid DeliveryId { get; private set; }
    public Guid OrderId { get; private set; }

    /// <summary>The product, with its names, unit and price copied in from the delivery.</summary>
    public Guid ProductId { get; private set; }
    public string ProductNameBn { get; private set; }
    public string ProductNameEn { get; private set; }
    public string Unit { get; private set; }
    public decimal UnitPrice { get; private set; }

    /// <summary>When the delivery was handed over (UTC).</summary>
    public DateTimeOffset DeliveredAt { get; private set; }

    public ComplaintReason Reason { get; private set; }

    /// <summary>How much of the product was bad.</summary>
    public decimal Quantity { get; private set; }

    public string? Description { get; private set; }

    /// <summary>The photo's file name in the private photo folder, or null.</summary>
    public string? PhotoFileName { get; private set; }

    public ComplaintStatus Status { get; private set; }

    /// <summary>The money given back (BDT) when credited, else null.</summary>
    public decimal? CreditAmount { get; private set; }

    /// <summary>Ops' note to the buyer (why it was rejected, or anything about the credit).</summary>
    public string? ResolutionNote { get; private set; }

    public Guid CreatedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid? ResolvedByUserId { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }

    /// <summary>What the bad quantity cost the buyer: the most that can be credited (BDT).</summary>
    public decimal ClaimedAmount => decimal.Round(Quantity * UnitPrice, 2);

    /// <summary>Attaches the photo (saved by the service before the complaint is stored).</summary>
    public void SetPhoto(string fileName)
    {
        PhotoFileName = fileName;
    }

    /// <summary>Gives money back to the buyer's wallet: more than 0 and at most <see cref="ClaimedAmount"/>.</summary>
    public void Credit(decimal amount, string? note, Guid userId, DateTimeOffset now)
    {
        EnsureOpen();

        if (amount <= 0 || amount > ClaimedAmount || decimal.Round(amount, 2) != amount)
        {
            throw new BusinessRuleException(
                "complaint.invalid_credit", $"The credit must be above 0 and at most {ClaimedAmount:0.##}, with at most 2 decimals.");
        }

        Status = ComplaintStatus.Credited;
        CreditAmount = amount;
        ResolutionNote = CleanNote(note);
        ResolvedByUserId = userId;
        ResolvedAt = now;
    }

    /// <summary>Turns the complaint down. The buyer sees the note, so it is required.</summary>
    public void Reject(string note, Guid userId, DateTimeOffset now)
    {
        EnsureOpen();

        var cleanNote = CleanNote(note);
        if (cleanNote == null || cleanNote.Length < 2)
        {
            throw new BusinessRuleException("complaint.note_required", "Tell the buyer why the complaint is rejected.");
        }

        Status = ComplaintStatus.Rejected;
        ResolutionNote = cleanNote;
        ResolvedByUserId = userId;
        ResolvedAt = now;
    }

    private void EnsureOpen()
    {
        if (Status != ComplaintStatus.Open)
        {
            throw new BusinessRuleException("complaint.already_resolved", "This complaint has already been resolved.");
        }
    }

    private static string? CleanNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return null;
        }

        var trimmed = note.Trim();
        if (trimmed.Length > MaxNoteLength)
        {
            throw new BusinessRuleException("complaint.note_too_long", $"The note can be at most {MaxNoteLength} characters.");
        }

        return trimmed;
    }
}
