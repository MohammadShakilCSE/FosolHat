using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;
using Xunit;

namespace FosolHat.Domain.Tests.Fulfillment;

public class ShipmentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);

    private readonly Guid _cycleId = Guid.NewGuid();
    private readonly Guid _hubId = Guid.NewGuid();
    private readonly DeliveryBuyer _buyer = new(Guid.NewGuid(), "Spice Garden", "+8801711111111", "House 5, Road 2", "Dhanmondi");
    private readonly DeliveryOrderLine _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 10, 60);

    private Shipment CreateShipment()
    {
        return new Shipment(_cycleId, _hubId, " Dhaka Metro-Ta 11-2233 ", "Karim", "01711000000", Now);
    }

    private Delivery PackedDelivery(Guid? hubId = null, Guid? cycleId = null)
    {
        var delivery = new Delivery(cycleId ?? _cycleId, Guid.NewGuid(), _buyer, [_tomato], DeliverySlot.Morning, Now);
        delivery.Assign(hubId ?? _hubId, null, Now);
        delivery.AddCrate("FH-001", Guid.NewGuid(), Now);
        delivery.MarkPacked(Now);
        return delivery;
    }

    [Fact]
    public void A_new_shipment_is_loading_with_trimmed_truck_details()
    {
        var shipment = CreateShipment();

        Assert.Equal(ShipmentStatus.Loading, shipment.Status);
        Assert.Equal("Dhaka Metro-Ta 11-2233", shipment.VehicleNumber);
    }

    [Theory]
    [InlineData("", "Karim", "01711000000", "shipment.vehicle_required")]
    [InlineData("DM-1", " ", "01711000000", "shipment.driver_required")]
    [InlineData("DM-1", "Karim", "", "shipment.driver_phone_required")]
    public void Truck_details_are_required(string vehicle, string driver, string phone, string code)
    {
        var exception = Assert.Throws<BusinessRuleException>(() => new Shipment(_cycleId, _hubId, vehicle, driver, phone, Now));
        Assert.Equal(code, exception.Code);
    }

    [Fact]
    public void Loading_puts_a_packed_delivery_on_the_truck_once()
    {
        var shipment = CreateShipment();
        var delivery = PackedDelivery();

        shipment.Load(delivery, Now);

        Assert.Equal(shipment.Id, delivery.ShipmentId);
        var exception = Assert.Throws<BusinessRuleException>(() => CreateShipment().Load(delivery, Now));
        Assert.Equal("delivery.already_on_shipment", exception.Code);
    }

    [Fact]
    public void Loading_refuses_another_hub_another_week_or_an_unpacked_delivery()
    {
        var shipment = CreateShipment();

        var otherHub = Assert.Throws<BusinessRuleException>(() => shipment.Load(PackedDelivery(hubId: Guid.NewGuid()), Now));
        Assert.Equal("shipment.wrong_hub", otherHub.Code);

        var otherWeek = Assert.Throws<BusinessRuleException>(() => shipment.Load(PackedDelivery(cycleId: Guid.NewGuid()), Now));
        Assert.Equal("shipment.wrong_cycle", otherWeek.Code);

        var packing = new Delivery(_cycleId, Guid.NewGuid(), _buyer, [_tomato], DeliverySlot.Morning, Now);
        packing.Assign(_hubId, null, Now);
        var notPacked = Assert.Throws<BusinessRuleException>(() => shipment.Load(packing, Now));
        Assert.Equal("delivery.not_packed", notPacked.Code);
    }

    [Fact]
    public void Unloading_takes_it_off_and_only_from_its_own_truck()
    {
        var shipment = CreateShipment();
        var delivery = PackedDelivery();
        shipment.Load(delivery, Now);

        var exception = Assert.Throws<BusinessRuleException>(() => CreateShipment().Unload(delivery, Now));
        Assert.Equal("shipment.delivery_not_on_it", exception.Code);

        shipment.Unload(delivery, Now);
        Assert.Null(delivery.ShipmentId);
    }

    [Fact]
    public void A_loaded_delivery_cannot_be_reopened()
    {
        var delivery = PackedDelivery();
        CreateShipment().Load(delivery, Now);

        var exception = Assert.Throws<BusinessRuleException>(() => delivery.ReopenPacking(Now));
        Assert.Equal("delivery.on_shipment", exception.Code);
    }

    [Fact]
    public void Dispatch_needs_a_delivery_then_nothing_can_change_until_arrival()
    {
        var shipment = CreateShipment();
        var delivery = PackedDelivery();

        var empty = Assert.Throws<BusinessRuleException>(() => shipment.Dispatch(0, Now));
        Assert.Equal("shipment.empty", empty.Code);

        var early = Assert.Throws<BusinessRuleException>(() => shipment.Arrive(Now));
        Assert.Equal("shipment.not_in_transit", early.Code);

        shipment.Load(delivery, Now);
        shipment.Dispatch(1, Now);
        Assert.Equal(ShipmentStatus.InTransit, shipment.Status);

        var unload = Assert.Throws<BusinessRuleException>(() => shipment.Unload(delivery, Now));
        Assert.Equal("shipment.already_dispatched", unload.Code);
        var truck = Assert.Throws<BusinessRuleException>(() => shipment.SetTruck("DM-2", "Rafiq", "01711000001", Now));
        Assert.Equal("shipment.already_dispatched", truck.Code);

        shipment.Arrive(Now.AddHours(6));
        Assert.Equal(ShipmentStatus.Arrived, shipment.Status);
        Assert.Equal(Now.AddHours(6), shipment.ArrivedAt);
    }

    [Fact]
    public void A_delivery_on_a_truck_is_picked_up_only_after_the_truck_arrived()
    {
        var shipment = CreateShipment();
        var delivery = PackedDelivery();
        shipment.Load(delivery, Now);
        shipment.Dispatch(1, Now);

        var onTheWay = Assert.Throws<BusinessRuleException>(() => delivery.PickUp(shipment, Now));
        Assert.Equal("delivery.shipment_not_arrived", onTheWay.Code);

        var notGiven = Assert.Throws<BusinessRuleException>(() => delivery.PickUp(null, Now));
        Assert.Equal("delivery.shipment_not_arrived", notGiven.Code);

        shipment.Arrive(Now);
        delivery.PickUp(shipment, Now);
        Assert.Equal(DeliveryStatus.OutForDelivery, delivery.Status);
    }

    [Fact]
    public void Scanning_a_crate_loads_its_delivery_and_marks_the_crate()
    {
        var shipment = CreateShipment();
        var delivery = PackedDelivery();

        shipment.LoadCrate(delivery, " fh-001 ", Now);

        Assert.Equal(shipment.Id, delivery.ShipmentId);
        Assert.Equal(Now, delivery.Crates[0].LoadedAt);

        // A second scan of the same crate is harmless and keeps the first time.
        shipment.LoadCrate(delivery, "FH-001", Now.AddMinutes(5));
        Assert.Equal(Now, delivery.Crates[0].LoadedAt);
    }

    [Fact]
    public void Scanning_checks_the_truck_and_the_crate()
    {
        var shipment = CreateShipment();
        var delivery = PackedDelivery();
        CreateShipment().Load(delivery, Now);

        var otherTruck = Assert.Throws<BusinessRuleException>(() => shipment.LoadCrate(delivery, "FH-001", Now));
        Assert.Equal("delivery.already_on_shipment", otherTruck.Code);

        var otherHub = Assert.Throws<BusinessRuleException>(() => shipment.LoadCrate(PackedDelivery(hubId: Guid.NewGuid()), "FH-001", Now));
        Assert.Equal("shipment.wrong_hub", otherHub.Code);

        var unknownCrate = Assert.Throws<BusinessRuleException>(() => shipment.LoadCrate(PackedDelivery(), "FH-999", Now));
        Assert.Equal("crate.not_found", unknownCrate.Code);
    }

    [Fact]
    public void Unloading_forgets_which_crates_were_scanned()
    {
        var shipment = CreateShipment();
        var delivery = PackedDelivery();
        shipment.LoadCrate(delivery, "FH-001", Now);

        shipment.Unload(delivery, Now);

        Assert.Null(delivery.Crates[0].LoadedAt);
    }
}
