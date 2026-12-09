using System.ComponentModel.DataAnnotations;
using FosolHat.Application.Common;
using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Dtos;

/// <summary>A farmer who supplies a hub.</summary>
/// <param name="Id">Farmer id.</param>
/// <param name="HubId">The hub the farmer brings the harvest to.</param>
/// <param name="HubName">The hub's name, or null if it no longer exists.</param>
/// <param name="Name">Full name.</param>
/// <param name="PhoneNumber">Mobile number for SMS, e.g. "+8801712345678".</param>
/// <param name="Village">Village (and union).</param>
/// <param name="BkashNumber">bKash number for payouts, or null if paid in cash.</param>
/// <param name="IsActive">False when the farmer no longer supplies us.</param>
/// <param name="CreatedAt">When the farmer was registered (UTC).</param>
/// <param name="UpdatedAt">When the record last changed (UTC).</param>
public record FarmerDto(
    Guid Id,
    Guid HubId,
    string? HubName,
    string Name,
    string PhoneNumber,
    string Village,
    string? BkashNumber,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static FarmerDto From(Farmer farmer, string? hubName)
    {
        return new FarmerDto(
            farmer.Id, farmer.HubId, hubName, farmer.Name, farmer.PhoneNumber, farmer.Village, farmer.BkashNumber, farmer.IsActive,
            farmer.CreatedAt, farmer.UpdatedAt);
    }
}

/// <summary>Body for registering or changing a farmer (ops: any hub).</summary>
/// <param name="HubId">The hub the farmer brings the harvest to. Must be active for a new farmer or a move.</param>
/// <param name="Name">Full name, 2 to 150 characters.</param>
/// <param name="PhoneNumber">Mobile number. One farmer per number.</param>
/// <param name="Village">Village (and union), 2 to 150 characters.</param>
/// <param name="BkashNumber">bKash number for payouts; leave empty if paid in cash.</param>
public record SaveFarmerRequest(
    Guid HubId,
    [Required, StringLength(150, MinimumLength = 2)] string Name,
    [Required][BangladeshMobileNumber] string PhoneNumber,
    [Required, StringLength(150, MinimumLength = 2)] string Village,
    [BangladeshMobileNumber] string? BkashNumber);

/// <summary>Body for a hub agent registering or changing a farmer of their own hub.</summary>
/// <param name="Name">Full name, 2 to 150 characters.</param>
/// <param name="PhoneNumber">Mobile number. One farmer per number.</param>
/// <param name="Village">Village (and union), 2 to 150 characters.</param>
/// <param name="BkashNumber">bKash number for payouts; leave empty if paid in cash.</param>
public record SaveFieldFarmerRequest(
    [Required, StringLength(150, MinimumLength = 2)] string Name,
    [Required][BangladeshMobileNumber] string PhoneNumber,
    [Required, StringLength(150, MinimumLength = 2)] string Village,
    [BangladeshMobileNumber] string? BkashNumber);
