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
/// <param name="Crops">What the farmer grows, ordered by English name.</param>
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
    DateTimeOffset UpdatedAt,
    List<FarmerCropDto> Crops)
{
    public static FarmerDto From(Farmer farmer, string? hubName)
    {
        var crops = new List<FarmerCropDto>();
        foreach (var crop in farmer.Crops.OrderBy(c => c.ProductNameEn))
        {
            crops.Add(new FarmerCropDto(crop.ProductId, crop.ProductNameBn, crop.ProductNameEn, crop.Unit, crop.WeeklyQuantity));
        }

        return new FarmerDto(
            farmer.Id, farmer.HubId, hubName, farmer.Name, farmer.PhoneNumber, farmer.Village, farmer.BkashNumber, farmer.IsActive,
            farmer.CreatedAt, farmer.UpdatedAt, crops);
    }
}

/// <summary>A product a farmer grows.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="ProductNameBn">Name in Bangla.</param>
/// <param name="ProductNameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="WeeklyQuantity">How many units the farmer can usually bring in a week, or null when not known.</param>
public record FarmerCropDto(Guid ProductId, string ProductNameBn, string ProductNameEn, string Unit, decimal? WeeklyQuantity);

/// <summary>Body for adding a crop to a farmer, or changing it.</summary>
/// <param name="WeeklyQuantity">
/// How many units the farmer can usually bring in a week (more than 0, at most 100 000, up to 3 decimals for Kg, whole
/// numbers for pieces and dozens); null when not known.
/// </param>
public record SaveFarmerCropRequest([Range(0.001, 100_000)] decimal? WeeklyQuantity);

/// <summary>A product that can be chosen as a farmer's crop.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
public record CropProductDto(Guid ProductId, string NameBn, string NameEn, string Unit)
{
    public static CropProductDto From(ProductInfo product)
    {
        return new CropProductDto(product.ProductId, product.NameBn, product.NameEn, product.Unit);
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
