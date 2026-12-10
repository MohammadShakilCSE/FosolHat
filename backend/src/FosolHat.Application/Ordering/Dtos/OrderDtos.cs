using System.ComponentModel.DataAnnotations;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Dtos;

/// <summary>A buyer organization's order for one cycle, with its lines.</summary>
/// <param name="Id">Order id.</param>
/// <param name="CycleId">The cycle (week) it is for.</param>
/// <param name="OrganizationId">The buyer organization that owns it.</param>
/// <param name="Market">Whose prices it uses: Dhaka or HubLocal.</param>
/// <param name="DeliverySlot">When on delivery day it arrives: Morning (6–10 am) or Afternoon (2–8 pm).</param>
/// <param name="Status">Draft (can still change), OnHold (waiting for payment), Locked (final) or Cancelled.</param>
/// <param name="FromStandingOrder">True when it was filled in automatically from the organization's standing order.</param>
/// <param name="FromFarmBox">True when it was filled in automatically from the organization's farm box.</param>
/// <param name="CutoffAt">Last moment the order can change (UTC).</param>
/// <param name="Total">What the buyer pays (BDT), taken from the wallet on delivery.</param>
/// <param name="Lines">The products ordered, by English name.</param>
/// <param name="CreatedAt">When it was created (UTC).</param>
/// <param name="UpdatedAt">When it last changed (UTC).</param>
/// <param name="LockedAt">When it was locked (UTC), or null.</param>
/// <param name="CancelledAt">When it was cancelled (UTC), or null.</param>
/// <param name="HeldAt">When it was put on hold (UTC), or null if it never was.</param>
/// <param name="HoldUntil">While on hold: when it is cancelled unless the wallet covers it (UTC); otherwise null.</param>
/// <param name="AmountToPay">On the buyer's pages, while on hold: what to add to the wallet so it goes ahead (BDT); otherwise null.</param>
/// <param name="Delivery">How far the delivery has got, once the locked order has one; otherwise null.</param>
public record OrderDto(
    Guid Id,
    Guid CycleId,
    Guid OrganizationId,
    Market Market,
    DeliverySlot DeliverySlot,
    OrderStatus Status,
    bool FromStandingOrder,
    bool FromFarmBox,
    DateTimeOffset CutoffAt,
    decimal Total,
    List<OrderLineDto> Lines,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? LockedAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset? HeldAt,
    DateTimeOffset? HoldUntil,
    decimal? AmountToPay,
    OrderDeliveryDto? Delivery)
{
    /// <summary>
    /// The order; pass <paramref name="delivery"/> on the buyer's pages, where the delivery status is shown, and
    /// <paramref name="amountToPay"/> for an order on hold.
    /// </summary>
    public static OrderDto From(Order order, OrderDeliveryDto? delivery = null, decimal? amountToPay = null)
    {
        var lines = new List<OrderLineDto>();
        foreach (var line in order.Lines.OrderBy(line => line.ProductNameEn))
        {
            lines.Add(OrderLineDto.From(line));
        }

        return new OrderDto(
            order.Id, order.CycleId, order.OrganizationId, order.Market, order.DeliverySlot, order.Status, order.FromStandingOrder, order.FarmBoxId != null,
            order.CutoffAt, order.Total, lines,
            order.CreatedAt, order.UpdatedAt, order.LockedAt, order.CancelledAt, order.HeldAt,
            order.Status == OrderStatus.OnHold ? order.HoldUntil : null, amountToPay, delivery);
    }
}

/// <summary>One product in an order.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="ProductNameBn">Name in Bangla, as it was when ordered.</param>
/// <param name="ProductNameEn">Name in English, as it was when ordered.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Quantity">How many units.</param>
/// <param name="UnitPrice">Price per unit (BDT) from the cycle's published price list.</param>
/// <param name="LineTotal">Quantity × unit price (BDT).</param>
public record OrderLineDto(
    Guid ProductId, string ProductNameBn, string ProductNameEn, string Unit, decimal Quantity, decimal UnitPrice, decimal LineTotal)
{
    public static OrderLineDto From(OrderLine line)
    {
        return new OrderLineDto(
            line.ProductId, line.ProductNameBn, line.ProductNameEn, line.Unit, line.Quantity, line.UnitPrice, line.LineTotal);
    }
}

/// <summary>How much of a product the buyer wants. 0 takes the product out of the order.</summary>
/// <param name="Quantity">Units to order: 0 to 10 000, up to 3 decimals for Kg, whole numbers for pieces and dozens.</param>
public record SetOrderLineRequest([Range(0, 10_000)] decimal Quantity);

/// <summary>When on delivery day the order should arrive.</summary>
/// <param name="DeliverySlot">Morning (6–10 am) or Afternoon (2–8 pm).</param>
public record ChangeDeliverySlotRequest([Required, EnumDataType(typeof(DeliverySlot))] DeliverySlot DeliverySlot);

/// <summary>One order in the admin list, without its lines.</summary>
/// <param name="Id">Order id.</param>
/// <param name="CycleId">The cycle (week) it is for.</param>
/// <param name="OrganizationId">The buyer organization that owns it.</param>
/// <param name="OrganizationName">The organization's name, or null if it no longer exists.</param>
/// <param name="Market">Whose prices it uses: Dhaka or HubLocal.</param>
/// <param name="Status">Draft, OnHold, Locked or Cancelled.</param>
/// <param name="FromStandingOrder">True when it was filled in automatically from the organization's standing order.</param>
/// <param name="FromFarmBox">True when it was filled in automatically from the organization's farm box.</param>
/// <param name="LineCount">How many products are in it.</param>
/// <param name="Total">What the buyer pays (BDT).</param>
/// <param name="UpdatedAt">When it last changed (UTC).</param>
/// <param name="HoldUntil">While on hold: when it is cancelled unless the wallet covers it (UTC); otherwise null.</param>
public record AdminOrderSummaryDto(
    Guid Id, Guid CycleId, Guid OrganizationId, string? OrganizationName, Market Market, OrderStatus Status, bool FromStandingOrder, bool FromFarmBox, int LineCount, decimal Total, DateTimeOffset UpdatedAt,
    DateTimeOffset? HoldUntil);

/// <summary>How much of one product all buyers have ordered in a cycle (cancelled orders not counted).</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="ProductNameBn">Name in Bangla.</param>
/// <param name="ProductNameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="TotalQuantity">Units ordered in total.</param>
/// <param name="OrderCount">How many orders contain the product.</param>
/// <param name="TotalAmount">What buyers pay for it in total (BDT).</param>
public record ProductDemandDto(
    Guid ProductId, string ProductNameBn, string ProductNameEn, string Unit, decimal TotalQuantity, int OrderCount, decimal TotalAmount);

/// <summary>Where an order's delivery is, for the buyer.</summary>
/// <param name="DeliveryId">The delivery.</param>
/// <param name="Progress">Packing, Packed, OutForDelivery or Delivered.</param>
/// <param name="PackedAt">When packing was done (UTC), or null.</param>
/// <param name="PickedUpAt">When the driver picked it up (UTC), or null.</param>
/// <param name="DeliveredAt">When it was handed over (UTC), or null.</param>
/// <param name="DeliveredTotal">What the buyer pays for what they accepted (BDT), or null before delivery.</param>
/// <param name="ReceiverName">Who received it, or null before delivery.</param>
/// <param name="DriverPhoneNumber">The driver's number while the order is on the way; otherwise null.</param>
/// <param name="AcceptedLines">What was accepted per product, once delivered.</param>
public record OrderDeliveryDto(
    Guid DeliveryId,
    DeliveryProgress Progress,
    DateTimeOffset? PackedAt,
    DateTimeOffset? PickedUpAt,
    DateTimeOffset? DeliveredAt,
    decimal? DeliveredTotal,
    string? ReceiverName,
    string? DriverPhoneNumber,
    List<AcceptedLineDto> AcceptedLines);

/// <summary>How much of one product the buyer accepted at the door.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="AcceptedQuantity">The accepted quantity (the rest was refused and is not paid for).</param>
public record AcceptedLineDto(Guid ProductId, decimal AcceptedQuantity);
