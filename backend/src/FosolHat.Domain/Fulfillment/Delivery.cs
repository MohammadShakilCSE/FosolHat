using System.Text.RegularExpressions;
using FosolHat.Domain.Common;

namespace FosolHat.Domain.Fulfillment;

/// <summary>
/// Getting one locked order to the buyer: packed into crates at a hub, picked up by a driver, handed over at the door.
/// Ops create deliveries from the cycle's locked orders and assign each one a hub and a driver.
/// Status: <see cref="DeliveryStatus.Pending"/> → Packed → OutForDelivery → Delivered. At most one delivery per order.
/// </summary>
public class Delivery : Entity
{
    private static readonly Regex QrCodePattern = new("^[A-Z0-9-]{3,50}$");

    private readonly List<DeliveryLine> _lines = new();
    private readonly List<Crate> _crates = new();

    // Needed by EF Core to load deliveries from the database.
    private Delivery()
    {
        OrganizationName = "";
        ContactPhone = "";
        DeliveryAddress = "";
        Area = "";
    }

    /// <param name="cycleId">The cycle (week) of the order.</param>
    /// <param name="orderId">The locked order (Ordering).</param>
    /// <param name="buyer">The buyer organization's name and where to deliver, copied in.</param>
    /// <param name="lines">The order's lines.</param>
    /// <param name="deliverySlot">When on delivery day the buyer wants it, copied from the order.</param>
    /// <param name="now">The current time (UTC).</param>
    public Delivery(
        Guid cycleId, Guid orderId, DeliveryBuyer buyer, IEnumerable<DeliveryOrderLine> lines, DeliverySlot deliverySlot, DateTimeOffset now)
    {
        DeliverySlot = deliverySlot;
        CycleId = cycleId;
        OrderId = orderId;
        OrganizationId = buyer.OrganizationId;
        OrganizationName = buyer.Name;
        ContactPhone = buyer.ContactPhone;
        DeliveryAddress = buyer.DeliveryAddress;
        Area = buyer.Area;
        Status = DeliveryStatus.Pending;
        CreatedAt = now;
        UpdatedAt = now;

        foreach (var line in lines)
        {
            _lines.Add(new DeliveryLine(line));
        }

        if (_lines.Count == 0)
        {
            throw new BusinessRuleException("delivery.no_lines", "An order without products can't be delivered.");
        }
    }

    /// <summary>The cycle (week). It belongs to the Cycles area.</summary>
    public Guid CycleId { get; private set; }

    /// <summary>The order being delivered (Ordering). Unique: one delivery per order.</summary>
    public Guid OrderId { get; private set; }

    /// <summary>The buyer organization (Identity).</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>The buyer's name, copied in when the delivery was created.</summary>
    public string OrganizationName { get; private set; }

    /// <summary>Who to call on arrival, copied in.</summary>
    public string ContactPhone { get; private set; }

    /// <summary>Where to deliver, copied in.</summary>
    public string DeliveryAddress { get; private set; }

    /// <summary>The buyer's area, e.g. "Dhanmondi", for planning the route.</summary>
    public string Area { get; private set; }

    /// <summary>When on delivery day it should arrive: Morning (6–10 am) or Afternoon (2–8 pm). Copied from the order.</summary>
    public DeliverySlot DeliverySlot { get; private set; }

    /// <summary>The hub that packs it (Supply), or null until ops choose one.</summary>
    public Guid? HubId { get; private set; }

    /// <summary>The driver (an Identity user with the Driver role), or null until ops choose one.</summary>
    public Guid? DriverUserId { get; private set; }

    /// <summary>The truck run (<see cref="Shipment"/>) it travels on from the hub to Dhaka, or null (picked up at the hub).</summary>
    public Guid? ShipmentId { get; private set; }

    public DeliveryStatus Status { get; private set; }

    /// <summary>Who signed for it at the door, after delivery.</summary>
    public string? ReceiverName { get; private set; }

    /// <summary>The driver's note at delivery (e.g. "2 kg tomatoes refused: soft"), or null.</summary>
    public string? Note { get; private set; }

    /// <summary>The file name of the driver's photo at the door (proof of delivery), or null.</summary>
    public string? ProofPhotoFileName { get; private set; }

    /// <summary>Where the driver's phone was when the delivery was handed over (GPS), or null when it wasn't shared.</summary>
    public decimal? DeliveredLatitude { get; private set; }

    /// <inheritdoc cref="DeliveredLatitude"/>
    public decimal? DeliveredLongitude { get; private set; }

    public DateTimeOffset? PackedAt { get; private set; }
    public DateTimeOffset? PickedUpAt { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<DeliveryLine> Lines => _lines;
    public IReadOnlyList<Crate> Crates => _crates;

    /// <summary>What the order is worth (BDT): the sum of the ordered line totals.</summary>
    public decimal OrderedTotal => _lines.Sum(line => line.OrderedTotal);

    /// <summary>What the buyer pays for what they accepted (BDT), or null before delivery.</summary>
    public decimal? DeliveredTotal => Status == DeliveryStatus.Delivered ? _lines.Sum(line => line.AcceptedTotal ?? 0) : null;

    /// <summary>
    /// Chooses the hub that packs it and the driver who delivers it (null = not chosen yet).
    /// The driver can change until pick-up; the hub only before packing is done.
    /// </summary>
    public void Assign(Guid? hubId, Guid? driverUserId, DateTimeOffset now)
    {
        if (Status == DeliveryStatus.OutForDelivery || Status == DeliveryStatus.Delivered)
        {
            throw new BusinessRuleException("delivery.already_picked_up", "The driver has already picked up this delivery.");
        }

        if (Status == DeliveryStatus.Packed && hubId != HubId)
        {
            throw new BusinessRuleException("delivery.already_packed", "This delivery is already packed at its hub.");
        }

        HubId = hubId;
        DriverUserId = driverUserId;
        UpdatedAt = now;
    }

    /// <summary>
    /// Adds a crate by the code on its QR sticker (letters, digits and "-", 3–50 characters; case doesn't matter).
    /// Only while packing. Returns the code as stored (capital letters).
    /// </summary>
    public string AddCrate(string qrCode, Guid packedByUserId, DateTimeOffset now)
    {
        EnsurePending();

        var code = NormalizeQrCode(qrCode);
        if (_crates.Any(crate => crate.QrCode == code))
        {
            throw new BusinessRuleException("crate.already_added", "This crate is already part of this delivery.");
        }

        _crates.Add(new Crate(CycleId, code, packedByUserId, now));
        UpdatedAt = now;
        return code;
    }

    /// <summary>Takes a crate out again (wrongly scanned). Only while packing.</summary>
    public void RemoveCrate(string qrCode, DateTimeOffset now)
    {
        EnsurePending();

        var code = NormalizeQrCode(qrCode);
        var crate = _crates.Find(c => c.QrCode == code);
        if (crate == null)
        {
            throw new BusinessRuleException("crate.not_found", "This crate isn't part of this delivery.");
        }

        _crates.Remove(crate);
        UpdatedAt = now;
    }

    /// <summary>The hub agent has packed every crate: the delivery waits for the driver.</summary>
    public void MarkPacked(DateTimeOffset now)
    {
        EnsurePending();

        if (_crates.Count == 0)
        {
            throw new BusinessRuleException("delivery.no_crates", "Scan at least one crate before marking it packed.");
        }

        Status = DeliveryStatus.Packed;
        PackedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Back to packing (a crate was forgotten). Only before the driver picks it up, and not while on a truck.</summary>
    public void ReopenPacking(DateTimeOffset now)
    {
        if (Status != DeliveryStatus.Packed)
        {
            throw new BusinessRuleException("delivery.not_packed", "Only a packed delivery that wasn't picked up yet can be reopened.");
        }

        if (ShipmentId != null)
        {
            throw new BusinessRuleException("delivery.on_shipment", "This delivery is loaded on a truck. Take it off the truck first.");
        }

        Status = DeliveryStatus.Pending;
        PackedAt = null;
        UpdatedAt = now;
    }

    /// <summary>
    /// The driver takes the packed crates: the delivery is on the way. When it travels on a truck,
    /// <paramref name="shipment"/> is that truck run, and it must have arrived in Dhaka.
    /// </summary>
    public void PickUp(Shipment? shipment, DateTimeOffset now)
    {
        if (Status != DeliveryStatus.Packed)
        {
            throw new BusinessRuleException("delivery.not_packed", "The hub hasn't finished packing this delivery.");
        }

        if (ShipmentId != null && (shipment == null || shipment.Id != ShipmentId || shipment.Status != ShipmentStatus.Arrived))
        {
            throw new BusinessRuleException("delivery.shipment_not_arrived", "The truck with this delivery hasn't reached Dhaka yet.");
        }

        Status = DeliveryStatus.OutForDelivery;
        PickedUpAt = now;
        UpdatedAt = now;
    }

    /// <summary>
    /// Keeps the driver's photo at the door (proof of delivery). Allowed while out for delivery (before handing over)
    /// and after delivery (a photo added later or retaken). Returns the previous file name, or null.
    /// </summary>
    public string? SetProofPhoto(string fileName, DateTimeOffset now)
    {
        if (Status != DeliveryStatus.OutForDelivery && Status != DeliveryStatus.Delivered)
        {
            throw new BusinessRuleException("delivery.not_out_for_delivery", "Pick up the delivery before adding a photo.");
        }

        var previousFileName = ProofPhotoFileName;
        ProofPhotoFileName = fileName;
        UpdatedAt = now;
        return previousFileName;
    }

    /// <summary>
    /// Hands the delivery over. <paramref name="acceptedQuantities"/> gives, for every product, how much the buyer accepted
    /// (0 up to the ordered quantity); the rest goes back. The buyer pays only for what they accepted.
    /// </summary>
    /// <param name="receiverName">Who received it (2–100 characters).</param>
    /// <param name="acceptedQuantities">The accepted quantity per product id; every product must be there.</param>
    /// <param name="note">Optional, e.g. why something was refused.</param>
    /// <param name="location">Where the driver's phone was (GPS), or null when it wasn't shared.</param>
    /// <param name="photoRequired">When true, a proof photo must have been added first (a runtime setting).</param>
    /// <param name="now">The current time (UTC).</param>
    public void Complete(
        string receiverName,
        IReadOnlyDictionary<Guid, decimal> acceptedQuantities,
        string? note,
        DeliveryLocation? location,
        bool photoRequired,
        DateTimeOffset now)
    {
        if (Status != DeliveryStatus.OutForDelivery)
        {
            throw new BusinessRuleException("delivery.not_out_for_delivery", "Pick up the delivery before completing it.");
        }

        if (photoRequired && ProofPhotoFileName == null)
        {
            throw new BusinessRuleException("delivery.photo_required", "Take a photo of the delivery at the door first.");
        }

        if (location != null && !location.IsValid())
        {
            throw new BusinessRuleException("delivery.invalid_location", "The GPS location is not a valid place on Earth.");
        }

        var receiver = receiverName.Trim();
        if (receiver.Length < 2 || receiver.Length > 100)
        {
            throw new BusinessRuleException("delivery.receiver_required", "Write the name of the person who received it (2–100 characters).");
        }

        foreach (var productId in acceptedQuantities.Keys)
        {
            if (!_lines.Any(line => line.ProductId == productId))
            {
                throw new BusinessRuleException("delivery_line.not_found", "A product that isn't in this delivery was sent.");
            }
        }

        foreach (var line in _lines)
        {
            if (!acceptedQuantities.TryGetValue(line.ProductId, out var accepted))
            {
                throw new BusinessRuleException("delivery.line_missing", $"Say how much {line.ProductNameEn} the buyer accepted.");
            }

            line.Accept(accepted);
        }

        var trimmedNote = note?.Trim();
        Note = string.IsNullOrEmpty(trimmedNote) ? null : trimmedNote;
        ReceiverName = receiver;
        DeliveredLatitude = location?.Latitude;
        DeliveredLongitude = location?.Longitude;
        Status = DeliveryStatus.Delivered;
        DeliveredAt = now;
        UpdatedAt = now;
    }

    /// <summary>Puts the delivery on a truck run. Called by <see cref="Shipment.Load"/>, which checks the hub and cycle.</summary>
    internal void LoadOnto(Guid shipmentId, DateTimeOffset now)
    {
        if (Status != DeliveryStatus.Packed)
        {
            throw new BusinessRuleException("delivery.not_packed", "Only a packed delivery can be loaded on a truck.");
        }

        if (ShipmentId != null)
        {
            throw new BusinessRuleException("delivery.already_on_shipment", "This delivery is already on a truck.");
        }

        ShipmentId = shipmentId;
        UpdatedAt = now;
    }

    /// <summary>Takes the delivery off its truck run. Called by <see cref="Shipment.Unload"/>.</summary>
    internal void UnloadFromShipment(DateTimeOffset now)
    {
        ShipmentId = null;
        foreach (var crate in _crates)
        {
            crate.ClearLoaded();
        }
        UpdatedAt = now;
    }

    // Called by Shipment.LoadCrate once the delivery is on the truck.
    internal void MarkCrateLoaded(string qrCode, DateTimeOffset now)
    {
        var code = NormalizeQrCode(qrCode);
        var crate = _crates.Find(c => c.QrCode == code);
        if (crate == null)
        {
            throw new BusinessRuleException("crate.not_found", "This crate isn't part of this delivery.");
        }

        crate.MarkLoaded(now);
        UpdatedAt = now;
    }

    private void EnsurePending()
    {
        if (Status != DeliveryStatus.Pending)
        {
            throw new BusinessRuleException("delivery.already_packed", "This delivery is already packed. Reopen it to change its crates.");
        }
    }

    /// <summary>
    /// The code as stored: trimmed, in capital letters. Throws BusinessRuleException (crate.invalid_code) unless it has
    /// 3–50 letters, digits or dashes.
    /// </summary>
    public static string NormalizeQrCode(string qrCode)
    {
        var code = qrCode.Trim().ToUpperInvariant();
        if (!QrCodePattern.IsMatch(code))
        {
            throw new BusinessRuleException("crate.invalid_code", "A crate code has 3–50 letters, digits or dashes.");
        }

        return code;
    }
}
