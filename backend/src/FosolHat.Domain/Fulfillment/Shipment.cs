using FosolHat.Domain.Common;

namespace FosolHat.Domain.Fulfillment;

/// <summary>
/// One truck run from a hub to the Dhaka depot, carrying the hub's packed deliveries (with their crates).
/// Status: <see cref="ShipmentStatus.Loading"/> → InTransit (dispatched) → Arrived. Drivers pick up a delivery that
/// travels on a truck only after the truck has arrived. Deliveries without a shipment are picked up at the hub.
/// </summary>
public class Shipment : Entity
{
    // Needed by EF Core to load shipments from the database.
    private Shipment()
    {
        VehicleNumber = "";
        TruckDriverName = "";
        TruckDriverPhone = "";
    }

    /// <param name="cycleId">The cycle (week).</param>
    /// <param name="hubId">The hub the truck leaves from.</param>
    /// <param name="vehicleNumber">The truck's number plate, e.g. "Dhaka Metro-Ta 11-2233".</param>
    /// <param name="truckDriverName">Who drives the truck (often a hired driver, not an app user).</param>
    /// <param name="truckDriverPhone">The truck driver's phone number, to call on the way.</param>
    /// <param name="now">The current time (UTC).</param>
    public Shipment(Guid cycleId, Guid hubId, string vehicleNumber, string truckDriverName, string truckDriverPhone, DateTimeOffset now)
    {
        CycleId = cycleId;
        HubId = hubId;
        Status = ShipmentStatus.Loading;
        CreatedAt = now;
        VehicleNumber = "";
        TruckDriverName = "";
        TruckDriverPhone = "";
        SetTruck(vehicleNumber, truckDriverName, truckDriverPhone, now);
    }

    /// <summary>The cycle (week).</summary>
    public Guid CycleId { get; private set; }

    /// <summary>The hub the truck leaves from (Supply). Only this hub's deliveries can be loaded.</summary>
    public Guid HubId { get; private set; }

    /// <summary>The truck's number plate.</summary>
    public string VehicleNumber { get; private set; }

    /// <summary>Who drives the truck.</summary>
    public string TruckDriverName { get; private set; }

    /// <summary>The truck driver's phone number.</summary>
    public string TruckDriverPhone { get; private set; }

    public ShipmentStatus Status { get; private set; }

    public DateTimeOffset? DispatchedAt { get; private set; }
    public DateTimeOffset? ArrivedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Changes the truck and its driver. Only while loading.</summary>
    public void SetTruck(string vehicleNumber, string truckDriverName, string truckDriverPhone, DateTimeOffset now)
    {
        EnsureLoading();

        var vehicle = vehicleNumber.Trim();
        var driverName = truckDriverName.Trim();
        var driverPhone = truckDriverPhone.Trim();
        if (vehicle.Length < 2 || vehicle.Length > 50)
        {
            throw new BusinessRuleException("shipment.vehicle_required", "Write the truck's number plate (2–50 characters).");
        }
        if (driverName.Length < 2 || driverName.Length > 100)
        {
            throw new BusinessRuleException("shipment.driver_required", "Write the truck driver's name (2–100 characters).");
        }
        if (driverPhone.Length < 5 || driverPhone.Length > 20)
        {
            throw new BusinessRuleException("shipment.driver_phone_required", "Write the truck driver's phone number.");
        }

        VehicleNumber = vehicle;
        TruckDriverName = driverName;
        TruckDriverPhone = driverPhone;
        UpdatedAt = now;
    }

    /// <summary>
    /// Puts a packed delivery of this hub and cycle on the truck. Only while loading.
    /// </summary>
    public void Load(Delivery delivery, DateTimeOffset now)
    {
        EnsureLoading();

        if (delivery.CycleId != CycleId)
        {
            throw new BusinessRuleException("shipment.wrong_cycle", "This delivery belongs to another week.");
        }
        if (delivery.HubId != HubId)
        {
            throw new BusinessRuleException("shipment.wrong_hub", "This delivery is packed at another hub.");
        }

        delivery.LoadOnto(Id, now);
        UpdatedAt = now;
    }

    /// <summary>
    /// A crate was scanned at the truck. The first crate of a delivery puts the delivery on the truck (same checks as
    /// <see cref="Load"/>); every crate is then marked as loaded. Only while loading.
    /// </summary>
    public void LoadCrate(Delivery delivery, string qrCode, DateTimeOffset now)
    {
        EnsureLoading();

        // Checked before loading, so a wrong crate doesn't put the delivery on the truck.
        var code = Delivery.NormalizeQrCode(qrCode);
        if (!delivery.Crates.Any(crate => crate.QrCode == code))
        {
            throw new BusinessRuleException("crate.not_found", "This crate isn't part of this delivery.");
        }

        if (delivery.ShipmentId != Id)
        {
            // Not on this truck yet. Load checks the hub and week, and refuses a delivery on another truck.
            Load(delivery, now);
        }

        delivery.MarkCrateLoaded(code, now);
        UpdatedAt = now;
    }

    /// <summary>Takes a delivery off the truck again (its crates count as not loaded any more). Only while loading.</summary>
    public void Unload(Delivery delivery, DateTimeOffset now)
    {
        EnsureLoading();

        if (delivery.ShipmentId != Id)
        {
            throw new BusinessRuleException("shipment.delivery_not_on_it", "This delivery isn't on this truck.");
        }

        delivery.UnloadFromShipment(now);
        UpdatedAt = now;
    }

    /// <summary>The truck leaves the hub. <paramref name="deliveryCount"/> is how many deliveries are loaded (at least one).</summary>
    public void Dispatch(int deliveryCount, DateTimeOffset now)
    {
        EnsureLoading();

        if (deliveryCount == 0)
        {
            throw new BusinessRuleException("shipment.empty", "Load at least one delivery before the truck leaves.");
        }

        Status = ShipmentStatus.InTransit;
        DispatchedAt = now;
        UpdatedAt = now;
    }

    /// <summary>The truck reached the Dhaka depot: its deliveries can be picked up by the drivers.</summary>
    public void Arrive(DateTimeOffset now)
    {
        if (Status != ShipmentStatus.InTransit)
        {
            throw new BusinessRuleException("shipment.not_in_transit", "Only a truck on the way can arrive.");
        }

        Status = ShipmentStatus.Arrived;
        ArrivedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Throws unless the truck is still being loaded (also used before deleting a shipment).</summary>
    public void EnsureLoading()
    {
        if (Status != ShipmentStatus.Loading)
        {
            throw new BusinessRuleException("shipment.already_dispatched", "The truck has already left.");
        }
    }
}
