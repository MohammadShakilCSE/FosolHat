using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Fulfillment;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Fulfillment.Dtos;

/// <summary>One buyer's order on its way: where it is packed, who drives it, and what was accepted at the door.</summary>
/// <param name="Id">Delivery id.</param>
/// <param name="CycleId">The cycle (week).</param>
/// <param name="OrderId">The order being delivered.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="OrganizationName">The buyer's name.</param>
/// <param name="ContactPhone">Who to call on arrival.</param>
/// <param name="DeliveryAddress">Where to deliver.</param>
/// <param name="Area">The buyer's area.</param>
/// <param name="DeliverySlot">Morning (6–10 am) or Afternoon (2–8 pm).</param>
/// <param name="HubId">The hub that packs it, or null if not chosen yet.</param>
/// <param name="HubName">The hub's name, or null.</param>
/// <param name="DriverUserId">The driver, or null if not chosen yet.</param>
/// <param name="DriverPhoneNumber">The driver's phone number, or null.</param>
/// <param name="ShipmentId">The truck run it travels on to Dhaka, or null (picked up at the hub).</param>
/// <param name="ShipmentStatus">That truck's status (Loading, InTransit, Arrived), or null. Drivers pick up only after Arrived.</param>
/// <param name="Status">Pending, Packed, OutForDelivery or Delivered.</param>
/// <param name="OrderedTotal">What the order is worth (BDT).</param>
/// <param name="DeliveredTotal">What the buyer pays for what they accepted (BDT), or null before delivery.</param>
/// <param name="ReceiverName">Who received it, after delivery.</param>
/// <param name="Note">The driver's note at delivery, or null.</param>
/// <param name="Lines">The products, in English name order.</param>
/// <param name="Crates">The packed crates, in packing order.</param>
/// <param name="HasProofPhoto">True when the driver took a photo at the door (GET .../photo returns it).</param>
/// <param name="DeliveredLatitude">Where the driver's phone was at hand-over (GPS), or null.</param>
/// <param name="DeliveredLongitude">See <paramref name="DeliveredLatitude"/>.</param>
/// <param name="PackedAt">When packing was finished (UTC), or null.</param>
/// <param name="PickedUpAt">When the driver picked it up (UTC), or null.</param>
/// <param name="DeliveredAt">When it was handed over (UTC), or null.</param>
/// <param name="CreatedAt">When ops created it (UTC).</param>
/// <param name="UpdatedAt">When it last changed (UTC).</param>
public record DeliveryDto(
    Guid Id,
    Guid CycleId,
    Guid OrderId,
    Guid OrganizationId,
    string OrganizationName,
    string ContactPhone,
    string DeliveryAddress,
    string Area,
    DeliverySlot DeliverySlot,
    Guid? HubId,
    string? HubName,
    Guid? DriverUserId,
    string? DriverPhoneNumber,
    Guid? ShipmentId,
    ShipmentStatus? ShipmentStatus,
    DeliveryStatus Status,
    decimal OrderedTotal,
    decimal? DeliveredTotal,
    string? ReceiverName,
    string? Note,
    List<DeliveryLineDto> Lines,
    List<CrateDto> Crates,
    bool HasProofPhoto,
    decimal? DeliveredLatitude,
    decimal? DeliveredLongitude,
    DateTimeOffset? PackedAt,
    DateTimeOffset? PickedUpAt,
    DateTimeOffset? DeliveredAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static DeliveryDto From(Delivery delivery, string? hubName, string? driverPhoneNumber, ShipmentStatus? shipmentStatus)
    {
        var lines = new List<DeliveryLineDto>();
        foreach (var line in delivery.Lines.OrderBy(line => line.ProductNameEn))
        {
            lines.Add(DeliveryLineDto.From(line));
        }

        var crates = new List<CrateDto>();
        foreach (var crate in delivery.Crates.OrderBy(crate => crate.PackedAt))
        {
            crates.Add(new CrateDto(crate.QrCode, crate.PackedAt));
        }

        return new DeliveryDto(
            delivery.Id, delivery.CycleId, delivery.OrderId, delivery.OrganizationId, delivery.OrganizationName, delivery.ContactPhone,
            delivery.DeliveryAddress, delivery.Area, delivery.DeliverySlot, delivery.HubId, hubName, delivery.DriverUserId, driverPhoneNumber,
            delivery.ShipmentId, shipmentStatus, delivery.Status,
            delivery.OrderedTotal, delivery.DeliveredTotal, delivery.ReceiverName, delivery.Note, lines, crates,
            delivery.ProofPhotoFileName != null, delivery.DeliveredLatitude, delivery.DeliveredLongitude,
            delivery.PackedAt, delivery.PickedUpAt, delivery.DeliveredAt, delivery.CreatedAt, delivery.UpdatedAt);
    }
}

/// <summary>One product in a delivery.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="ProductNameBn">Name in Bangla.</param>
/// <param name="ProductNameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="OrderedQuantity">How many units were ordered.</param>
/// <param name="UnitPrice">Price per unit (BDT).</param>
/// <param name="AcceptedQuantity">How many units the buyer accepted, or null before delivery.</param>
/// <param name="OrderedTotal">Ordered quantity × unit price (BDT).</param>
/// <param name="AcceptedTotal">Accepted quantity × unit price (BDT), or null before delivery.</param>
public record DeliveryLineDto(
    Guid ProductId,
    string ProductNameBn,
    string ProductNameEn,
    string Unit,
    decimal OrderedQuantity,
    decimal UnitPrice,
    decimal? AcceptedQuantity,
    decimal OrderedTotal,
    decimal? AcceptedTotal)
{
    public static DeliveryLineDto From(DeliveryLine line)
    {
        return new DeliveryLineDto(
            line.ProductId, line.ProductNameBn, line.ProductNameEn, line.Unit, line.OrderedQuantity, line.UnitPrice,
            line.AcceptedQuantity, line.OrderedTotal, line.AcceptedTotal);
    }
}

/// <summary>A packed crate.</summary>
/// <param name="QrCode">The code on its QR sticker.</param>
/// <param name="PackedAt">When it was scanned (UTC).</param>
public record CrateDto(string QrCode, DateTimeOffset PackedAt);

/// <summary>Creates a delivery for every locked order of the cycle that doesn't have one yet.</summary>
/// <param name="CycleId">The cycle (week).</param>
public record GenerateDeliveriesRequest([Required] Guid CycleId);

/// <summary>The result of creating deliveries.</summary>
/// <param name="Created">How many deliveries were created now (0 when every locked order already had one).</param>
public record GenerateDeliveriesResultDto(int Created);

/// <summary>Chooses the packing hub and the driver. Null clears the choice.</summary>
/// <param name="HubId">The hub that packs it (must be open).</param>
/// <param name="DriverUserId">The driver: an active user with the Driver role.</param>
public record AssignDeliveryRequest(Guid? HubId, Guid? DriverUserId);

/// <summary>A crate scanned (or typed) at packing.</summary>
/// <param name="QrCode">The code on the QR sticker: 3–50 letters, digits or dashes.</param>
public record AddCrateRequest([Required, StringLength(50, MinimumLength = 3)] string QrCode);

/// <summary>Hands a delivery over.</summary>
/// <param name="ReceiverName">Who received it.</param>
/// <param name="Lines">How much of every product the buyer accepted.</param>
/// <param name="Note">Optional, e.g. why something was refused.</param>
/// <param name="Latitude">Where the driver's phone is (GPS), or null when the driver didn't share it. Send both or neither.</param>
/// <param name="Longitude">See <paramref name="Latitude"/>.</param>
public record CompleteDeliveryRequest(
    [Required, StringLength(100, MinimumLength = 2)] string ReceiverName,
    [Required] List<AcceptedLineRequest> Lines,
    [StringLength(300)] string? Note,
    [Range(-90, 90)] decimal? Latitude = null,
    [Range(-180, 180)] decimal? Longitude = null);

/// <summary>How much of one product the buyer accepted.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="AcceptedQuantity">0 up to the ordered quantity.</param>
public record AcceptedLineRequest(Guid ProductId, [Range(0, 10000)] decimal AcceptedQuantity);

/// <summary>A user who can be chosen as a delivery's driver.</summary>
/// <param name="UserId">User id.</param>
/// <param name="PhoneNumber">Their phone number.</param>
public record DriverDto(Guid UserId, string PhoneNumber);

/// <summary>A proof-of-delivery photo file.</summary>
/// <param name="Content">The image bytes.</param>
/// <param name="ContentType">"image/jpeg", "image/png" or "image/webp".</param>
public record DeliveryPhoto(byte[] Content, string ContentType);
