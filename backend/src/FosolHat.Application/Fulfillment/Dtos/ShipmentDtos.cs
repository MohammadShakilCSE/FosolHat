using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Fulfillment;

namespace FosolHat.Application.Fulfillment.Dtos;

/// <summary>A truck run from a hub to the Dhaka depot, with the deliveries it carries.</summary>
/// <param name="Id">Shipment id.</param>
/// <param name="CycleId">The cycle (week).</param>
/// <param name="HubId">The hub the truck leaves from.</param>
/// <param name="HubName">The hub's name, or null if it can't be found.</param>
/// <param name="VehicleNumber">The truck's number plate.</param>
/// <param name="TruckDriverName">Who drives the truck.</param>
/// <param name="TruckDriverPhone">The truck driver's phone number.</param>
/// <param name="Status">Loading, InTransit or Arrived.</param>
/// <param name="Deliveries">The deliveries on the truck, by area and buyer.</param>
/// <param name="CrateCount">How many crates are on the truck in total.</param>
/// <param name="DispatchedAt">When the truck left the hub (UTC), or null.</param>
/// <param name="ArrivedAt">When the truck reached Dhaka (UTC), or null.</param>
/// <param name="CreatedAt">When ops created it (UTC).</param>
public record ShipmentDto(
    Guid Id,
    Guid CycleId,
    Guid HubId,
    string? HubName,
    string VehicleNumber,
    string TruckDriverName,
    string TruckDriverPhone,
    ShipmentStatus Status,
    List<ShipmentDeliveryDto> Deliveries,
    int CrateCount,
    DateTimeOffset? DispatchedAt,
    DateTimeOffset? ArrivedAt,
    DateTimeOffset CreatedAt);

/// <summary>A delivery on a truck.</summary>
/// <param name="DeliveryId">Delivery id.</param>
/// <param name="OrganizationName">The buyer's name.</param>
/// <param name="Area">The buyer's area.</param>
/// <param name="Status">The delivery's status (Packed until a driver picks it up in Dhaka).</param>
/// <param name="CrateCodes">The codes of its crates.</param>
/// <param name="LoadedCrateCodes">The crates the hub agent has scanned onto the truck (a subset of <paramref name="CrateCodes"/>).</param>
public record ShipmentDeliveryDto(
    Guid DeliveryId,
    string OrganizationName,
    string Area,
    DeliveryStatus Status,
    List<string> CrateCodes,
    List<string> LoadedCrateCodes);

/// <summary>Creates a truck run for a hub.</summary>
/// <param name="CycleId">The cycle (week).</param>
/// <param name="HubId">The hub the truck leaves from (must be open).</param>
/// <param name="VehicleNumber">The truck's number plate.</param>
/// <param name="TruckDriverName">Who drives the truck.</param>
/// <param name="TruckDriverPhone">The truck driver's phone number.</param>
public record CreateShipmentRequest(
    [Required] Guid CycleId,
    [Required] Guid HubId,
    [Required, StringLength(50, MinimumLength = 2)] string VehicleNumber,
    [Required, StringLength(100, MinimumLength = 2)] string TruckDriverName,
    [Required, StringLength(20, MinimumLength = 5)] string TruckDriverPhone);

/// <summary>Changes the truck and its driver (only while loading).</summary>
/// <param name="VehicleNumber">The truck's number plate.</param>
/// <param name="TruckDriverName">Who drives the truck.</param>
/// <param name="TruckDriverPhone">The truck driver's phone number.</param>
public record UpdateShipmentRequest(
    [Required, StringLength(50, MinimumLength = 2)] string VehicleNumber,
    [Required, StringLength(100, MinimumLength = 2)] string TruckDriverName,
    [Required, StringLength(20, MinimumLength = 5)] string TruckDriverPhone);

/// <summary>Puts one packed delivery on the truck.</summary>
/// <param name="DeliveryId">The delivery (packed at the shipment's hub, same cycle).</param>
public record LoadDeliveryRequest([Required] Guid DeliveryId);

/// <summary>A crate scanned at the truck.</summary>
/// <param name="QrCode">The code on the QR sticker: 3–50 letters, digits or dashes.</param>
public record ScanCrateRequest([Required, StringLength(50, MinimumLength = 3)] string QrCode);

/// <summary>Truck loading at the hub agent's hub, for the latest cycle.</summary>
/// <param name="CycleId">The cycle (week) shown, or null if the hub has no deliveries yet.</param>
/// <param name="Trucks">The hub's shipments of that cycle, oldest first (loading ones and those that left).</param>
/// <param name="Waiting">Packed deliveries that are not on a truck yet.</param>
public record FieldLoadingDto(Guid? CycleId, List<ShipmentDto> Trucks, List<ShipmentDeliveryDto> Waiting);
