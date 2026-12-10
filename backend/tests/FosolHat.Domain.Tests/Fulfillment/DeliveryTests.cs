using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;
using Xunit;

namespace FosolHat.Domain.Tests.Fulfillment;

public class DeliveryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 20, 0, 0, TimeSpan.Zero);

    private readonly Guid _agentId = Guid.NewGuid();
    private readonly DeliveryBuyer _buyer = new(Guid.NewGuid(), "Spice Garden", "+8801711111111", "House 5, Road 2", "Dhanmondi");
    // 10 kg tomatoes at 60 and 12 cabbages at 35.
    private readonly DeliveryOrderLine _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 10, 60);
    private readonly DeliveryOrderLine _cabbage = new(Guid.NewGuid(), "বাঁধাকপি", "Cabbage", "Piece", 12, 35);

    private Delivery CreateDelivery()
    {
        return new Delivery(Guid.NewGuid(), Guid.NewGuid(), _buyer, [_tomato, _cabbage], DeliverySlot.Morning, Now);
    }

    private Delivery CreatePickedUpDelivery()
    {
        var delivery = CreateDelivery();
        delivery.AddCrate("FH-001", _agentId, Now);
        delivery.MarkPacked(Now);
        delivery.PickUp(null, Now);
        return delivery;
    }

    private Dictionary<Guid, decimal> Accepted(decimal tomato, decimal cabbage)
    {
        return new Dictionary<Guid, decimal> { [_tomato.ProductId] = tomato, [_cabbage.ProductId] = cabbage };
    }

    [Fact]
    public void A_new_delivery_copies_the_buyer_and_lines()
    {
        var delivery = CreateDelivery();

        Assert.Equal(DeliveryStatus.Pending, delivery.Status);
        Assert.Equal("Spice Garden", delivery.OrganizationName);
        Assert.Equal(2, delivery.Lines.Count);
        Assert.Equal(1020, delivery.OrderedTotal);
        Assert.Null(delivery.DeliveredTotal);
    }

    [Fact]
    public void A_delivery_without_lines_is_refused()
    {
        var exception = Assert.Throws<BusinessRuleException>(() => new Delivery(Guid.NewGuid(), Guid.NewGuid(), _buyer, [], DeliverySlot.Morning, Now));
        Assert.Equal("delivery.no_lines", exception.Code);
    }

    [Fact]
    public void Crate_codes_are_stored_in_capitals_and_only_once()
    {
        var delivery = CreateDelivery();

        var code = delivery.AddCrate("  fh-001 ", _agentId, Now);

        Assert.Equal("FH-001", code);
        var exception = Assert.Throws<BusinessRuleException>(() => delivery.AddCrate("FH-001", _agentId, Now));
        Assert.Equal("crate.already_added", exception.Code);
    }

    [Theory]
    [InlineData("AB")]
    [InlineData("FH 001")]
    [InlineData("FH_001")]
    public void A_bad_crate_code_is_refused(string code)
    {
        var exception = Assert.Throws<BusinessRuleException>(() => CreateDelivery().AddCrate(code, _agentId, Now));
        Assert.Equal("crate.invalid_code", exception.Code);
    }

    [Fact]
    public void A_crate_can_be_removed_while_packing()
    {
        var delivery = CreateDelivery();
        delivery.AddCrate("FH-001", _agentId, Now);

        delivery.RemoveCrate("fh-001", Now);

        Assert.Empty(delivery.Crates);
        var exception = Assert.Throws<BusinessRuleException>(() => delivery.RemoveCrate("FH-001", Now));
        Assert.Equal("crate.not_found", exception.Code);
    }

    [Fact]
    public void Packing_needs_a_crate()
    {
        var exception = Assert.Throws<BusinessRuleException>(() => CreateDelivery().MarkPacked(Now));
        Assert.Equal("delivery.no_crates", exception.Code);
    }

    [Fact]
    public void A_packed_delivery_can_be_reopened_but_not_changed()
    {
        var delivery = CreateDelivery();
        delivery.AddCrate("FH-001", _agentId, Now);
        delivery.MarkPacked(Now);

        var exception = Assert.Throws<BusinessRuleException>(() => delivery.AddCrate("FH-002", _agentId, Now));
        Assert.Equal("delivery.already_packed", exception.Code);

        delivery.ReopenPacking(Now);
        delivery.AddCrate("FH-002", _agentId, Now);
        Assert.Equal(DeliveryStatus.Pending, delivery.Status);
        Assert.Null(delivery.PackedAt);
        Assert.Equal(2, delivery.Crates.Count);
    }

    [Fact]
    public void Only_a_packed_delivery_can_be_picked_up()
    {
        var exception = Assert.Throws<BusinessRuleException>(() => CreateDelivery().PickUp(null, Now));
        Assert.Equal("delivery.not_packed", exception.Code);
    }

    [Fact]
    public void The_hub_cannot_change_after_packing_but_the_driver_can()
    {
        var delivery = CreateDelivery();
        var hubId = Guid.NewGuid();
        delivery.Assign(hubId, null, Now);
        delivery.AddCrate("FH-001", _agentId, Now);
        delivery.MarkPacked(Now);

        var driverId = Guid.NewGuid();
        delivery.Assign(hubId, driverId, Now);
        Assert.Equal(driverId, delivery.DriverUserId);

        var exception = Assert.Throws<BusinessRuleException>(() => delivery.Assign(Guid.NewGuid(), driverId, Now));
        Assert.Equal("delivery.already_packed", exception.Code);
    }

    [Fact]
    public void Nothing_can_be_assigned_after_pick_up()
    {
        var delivery = CreatePickedUpDelivery();

        var exception = Assert.Throws<BusinessRuleException>(() => delivery.Assign(null, Guid.NewGuid(), Now));
        Assert.Equal("delivery.already_picked_up", exception.Code);
    }

    [Fact]
    public void Completing_records_the_accepted_quantities_and_the_amount_to_pay()
    {
        var delivery = CreatePickedUpDelivery();

        delivery.Complete(" Rahim ", Accepted(tomato: 8.5m, cabbage: 12), "1.5 kg tomatoes soft", null, false, Now);

        Assert.Equal(DeliveryStatus.Delivered, delivery.Status);
        Assert.Equal("Rahim", delivery.ReceiverName);
        Assert.Equal(Now, delivery.DeliveredAt);
        // 8.5 × 60 + 12 × 35
        Assert.Equal(930, delivery.DeliveredTotal);
    }

    [Fact]
    public void Completing_needs_every_line()
    {
        var delivery = CreatePickedUpDelivery();
        var accepted = new Dictionary<Guid, decimal> { [_tomato.ProductId] = 10 };

        var exception = Assert.Throws<BusinessRuleException>(() => delivery.Complete("Rahim", accepted, null, null, false, Now));
        Assert.Equal("delivery.line_missing", exception.Code);
    }

    [Fact]
    public void Completing_refuses_an_unknown_product()
    {
        var delivery = CreatePickedUpDelivery();
        var accepted = Accepted(10, 12);
        accepted[Guid.NewGuid()] = 1;

        var exception = Assert.Throws<BusinessRuleException>(() => delivery.Complete("Rahim", accepted, null, null, false, Now));
        Assert.Equal("delivery_line.not_found", exception.Code);
    }

    [Theory]
    [InlineData(10.5, 12, "delivery_line.invalid_quantity")]
    [InlineData(-1, 12, "delivery_line.invalid_quantity")]
    [InlineData(10, 11.5, "delivery_line.whole_units_only")]
    public void Completing_refuses_a_bad_accepted_quantity(decimal tomato, decimal cabbage, string code)
    {
        var delivery = CreatePickedUpDelivery();

        var exception = Assert.Throws<BusinessRuleException>(() => delivery.Complete("Rahim", Accepted(tomato, cabbage), null, null, false, Now));
        Assert.Equal(code, exception.Code);
    }

    [Fact]
    public void Completing_needs_the_receiver_and_a_picked_up_delivery()
    {
        var notPickedUp = CreateDelivery();
        var notPickedUpException = Assert.Throws<BusinessRuleException>(() => notPickedUp.Complete("Rahim", Accepted(10, 12), null, null, false, Now));
        Assert.Equal("delivery.not_out_for_delivery", notPickedUpException.Code);

        var delivery = CreatePickedUpDelivery();
        var exception = Assert.Throws<BusinessRuleException>(() => delivery.Complete(" ", Accepted(10, 12), null, null, false, Now));
        Assert.Equal("delivery.receiver_required", exception.Code);
    }

    [Fact]
    public void Completing_keeps_the_gps_location()
    {
        var delivery = CreatePickedUpDelivery();

        delivery.Complete("Rahim", Accepted(10, 12), null, new DeliveryLocation(23.7461m, 90.3742m), false, Now);

        Assert.Equal(23.7461m, delivery.DeliveredLatitude);
        Assert.Equal(90.3742m, delivery.DeliveredLongitude);
    }

    [Fact]
    public void Completing_refuses_a_location_off_the_map()
    {
        var delivery = CreatePickedUpDelivery();

        var exception = Assert.Throws<BusinessRuleException>(
            () => delivery.Complete("Rahim", Accepted(10, 12), null, new DeliveryLocation(123, 90), false, Now));
        Assert.Equal("delivery.invalid_location", exception.Code);
    }

    [Fact]
    public void When_a_photo_is_required_completing_needs_one_first()
    {
        var delivery = CreatePickedUpDelivery();

        var exception = Assert.Throws<BusinessRuleException>(
            () => delivery.Complete("Rahim", Accepted(10, 12), null, null, true, Now));
        Assert.Equal("delivery.photo_required", exception.Code);

        delivery.SetProofPhoto("abc.jpg", Now);
        delivery.Complete("Rahim", Accepted(10, 12), null, null, true, Now);
        Assert.Equal(DeliveryStatus.Delivered, delivery.Status);
    }

    [Fact]
    public void A_proof_photo_can_be_added_only_after_pick_up_and_replaced_later()
    {
        var packing = CreateDelivery();
        var exception = Assert.Throws<BusinessRuleException>(() => packing.SetProofPhoto("abc.jpg", Now));
        Assert.Equal("delivery.not_out_for_delivery", exception.Code);

        var delivery = CreatePickedUpDelivery();
        Assert.Null(delivery.SetProofPhoto("first.jpg", Now));
        delivery.Complete("Rahim", Accepted(10, 12), null, null, false, Now);

        var previous = delivery.SetProofPhoto("second.png", Now);

        Assert.Equal("first.jpg", previous);
        Assert.Equal("second.png", delivery.ProofPhotoFileName);
    }
}
