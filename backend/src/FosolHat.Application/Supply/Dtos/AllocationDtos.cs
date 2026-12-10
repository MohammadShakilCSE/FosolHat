using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Dtos;

/// <summary>What one farmer supplies of one product in one cycle, with what was harvested so far.</summary>
/// <param name="Id">Allocation id.</param>
/// <param name="CycleId">The cycle (week).</param>
/// <param name="CycleOpenDate">The day the cycle opened (Dhaka date), to name the week; null if the cycle is gone.</param>
/// <param name="HubId">The hub the harvest is brought to.</param>
/// <param name="HubName">The hub's name, or null if it no longer exists.</param>
/// <param name="FarmerId">The farmer.</param>
/// <param name="FarmerName">The farmer's name, or null if the record no longer exists.</param>
/// <param name="FarmerPhoneNumber">The farmer's phone number, or null.</param>
/// <param name="ProductId">The product.</param>
/// <param name="ProductNameBn">Product name in Bangla.</param>
/// <param name="ProductNameEn">Product name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Quantity">Units the farmer is asked to supply.</param>
/// <param name="FarmerPrice">Price per unit for grade B (BDT).</param>
/// <param name="GradeAPremiumPercent">Extra for grade A, in percent.</param>
/// <param name="HarvestedGradeA">Units harvested as grade A (current logs only).</param>
/// <param name="HarvestedGradeB">Units harvested as grade B.</param>
/// <param name="Rejected">Units rejected (not paid).</param>
/// <param name="FarmerAmount">What the farmer earns for the harvest so far (BDT).</param>
/// <param name="HarvestLogs">Every weighing, oldest first, including corrected ones.</param>
/// <param name="CreatedAt">When it was planned (UTC).</param>
/// <param name="UpdatedAt">When it last changed (UTC).</param>
public record AllocationDto(
    Guid Id,
    Guid CycleId,
    DateOnly? CycleOpenDate,
    Guid HubId,
    string? HubName,
    Guid FarmerId,
    string? FarmerName,
    string? FarmerPhoneNumber,
    Guid ProductId,
    string ProductNameBn,
    string ProductNameEn,
    string Unit,
    decimal Quantity,
    decimal FarmerPrice,
    decimal GradeAPremiumPercent,
    decimal HarvestedGradeA,
    decimal HarvestedGradeB,
    decimal Rejected,
    decimal FarmerAmount,
    List<HarvestLogDto> HarvestLogs,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    /// <param name="allocation">The allocation with its harvest logs.</param>
    /// <param name="cycleOpenDate">The cycle's open date, or null.</param>
    /// <param name="hubName">The hub's name, or null.</param>
    /// <param name="farmer">The farmer, or null if not found.</param>
    public static AllocationDto From(Allocation allocation, DateOnly? cycleOpenDate, string? hubName, Farmer? farmer)
    {
        var logs = new List<HarvestLogDto>();
        foreach (var log in allocation.HarvestLogs.OrderBy(l => l.LoggedAt))
        {
            var isReplaced = allocation.HarvestLogs.Any(other => other.ReplacesHarvestLogId == log.Id);
            logs.Add(new HarvestLogDto(
                log.Id, log.Quantity, log.Grade, log.ReplacesHarvestLogId, isReplaced, log.Note, log.LoggedAt, log.PhotoFileName != null));
        }

        return new AllocationDto(
            allocation.Id, allocation.CycleId, cycleOpenDate, allocation.HubId, hubName,
            allocation.FarmerId, farmer?.Name, farmer?.PhoneNumber,
            allocation.ProductId, allocation.ProductNameBn, allocation.ProductNameEn, allocation.Unit,
            allocation.Quantity, allocation.FarmerPrice, allocation.GradeAPremiumPercent,
            allocation.HarvestedQuantity(HarvestGrade.A), allocation.HarvestedQuantity(HarvestGrade.B),
            allocation.HarvestedQuantity(HarvestGrade.Reject), allocation.FarmerAmount,
            logs, allocation.CreatedAt, allocation.UpdatedAt);
    }
}

/// <summary>One weighing on harvest day.</summary>
/// <param name="Id">Log id (created by the field app).</param>
/// <param name="Quantity">Units weighed or counted.</param>
/// <param name="Grade">A, B or Reject.</param>
/// <param name="ReplacesHarvestLogId">The earlier log this one corrects, or null.</param>
/// <param name="IsReplaced">True when a later log corrects this one: it no longer counts.</param>
/// <param name="Note">The agent's note, or null.</param>
/// <param name="LoggedAt">When it was logged (UTC).</param>
/// <param name="HasPhoto">True when the agent added a photo of the produce.</param>
public record HarvestLogDto(
    Guid Id, decimal Quantity, HarvestGrade Grade, Guid? ReplacesHarvestLogId, bool IsReplaced, string? Note, DateTimeOffset LoggedAt,
    bool HasPhoto);

/// <summary>A photo file of weighed produce.</summary>
/// <param name="Content">The image bytes.</param>
/// <param name="ContentType">"image/jpeg", "image/png" or "image/webp".</param>
public record HarvestPhoto(byte[] Content, string ContentType);

/// <summary>Body for planning what a farmer supplies this week.</summary>
/// <param name="CycleId">The cycle (week).</param>
/// <param name="FarmerId">An active farmer at an open hub.</param>
/// <param name="ProductId">A product on the cycle's published price list.</param>
/// <param name="Quantity">Units: more than 0, at most 100 000, up to 3 decimals for Kg, whole numbers for pieces and dozens.</param>
public record CreateAllocationRequest(Guid CycleId, Guid FarmerId, Guid ProductId, [Range(0, 100_000)] decimal Quantity);

/// <summary>Body for changing how much a farmer supplies.</summary>
/// <param name="Quantity">Units: more than 0, at most 100 000.</param>
public record ChangeAllocationRequest([Range(0, 100_000)] decimal Quantity);

/// <summary>Body for logging one weighing.</summary>
/// <param name="Id">A new id created by the field app (so a resent request isn't saved twice).</param>
/// <param name="Quantity">Units weighed or counted: more than 0, at most 100 000.</param>
/// <param name="Grade">A, B or Reject.</param>
/// <param name="ReplacesHarvestLogId">To correct an earlier log of the same allocation: its id. Otherwise null.</param>
/// <param name="Note">Optional, at most 300 characters.</param>
public record LogHarvestRequest(
    Guid Id,
    [Range(0, 100_000)] decimal Quantity,
    // Without this, a number like 7 would be accepted as a grade even though no such grade exists.
    [EnumDataType(typeof(HarvestGrade))] HarvestGrade Grade,
    Guid? ReplacesHarvestLogId,
    [StringLength(300)] string? Note);

/// <summary>A product buyers ordered more of than is planned, with farmers who grow it.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="ProductNameBn">Name in Bangla.</param>
/// <param name="ProductNameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Ordered">Units buyers ordered (all orders that aren't cancelled).</param>
/// <param name="Planned">Units already planned from farmers (every hub).</param>
/// <param name="Shortfall">Ordered minus planned: what is still missing.</param>
/// <param name="Farmers">
/// Suggested farmers, largest weekly quantity first, with how much to ask each for. Empty when no active farmer without
/// an allocation for this product grows it.
/// </param>
public record AllocationSuggestionDto(
    Guid ProductId,
    string ProductNameBn,
    string ProductNameEn,
    string Unit,
    decimal Ordered,
    decimal Planned,
    decimal Shortfall,
    List<SuggestedFarmerDto> Farmers);

/// <summary>A farmer suggested for a product.</summary>
/// <param name="FarmerId">Farmer id.</param>
/// <param name="FarmerName">Full name.</param>
/// <param name="HubId">The farmer's hub.</param>
/// <param name="HubName">The hub's name.</param>
/// <param name="WeeklyQuantity">What the farmer can usually bring in a week, or null when not known.</param>
/// <param name="SuggestedQuantity">How much to ask for: the weekly quantity, or less when that covers the shortfall.</param>
public record SuggestedFarmerDto(
    Guid FarmerId, string FarmerName, Guid HubId, string HubName, decimal? WeeklyQuantity, decimal SuggestedQuantity);
