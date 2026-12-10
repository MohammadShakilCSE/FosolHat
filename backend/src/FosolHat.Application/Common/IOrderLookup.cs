using FosolHat.Domain.Common;

namespace FosolHat.Application.Common;

/// <summary>
/// Read-only facts about buyers' orders, for business areas other than Ordering (Fulfillment: what to pack and deliver; Notifications: reminders, confirmations and orders waiting for payment; Supply: demand to plan for).
/// Implemented by the Ordering area in Infrastructure.
/// </summary>
public interface IOrderLookup
{
    /// <summary>The cycle's locked orders (final after the cut-off), with their lines.</summary>
    Task<List<LockedOrderInfo>> ListLockedAsync(Guid cycleId, CancellationToken cancellationToken);

    /// <summary>
    /// What buyers ordered in the cycle, added up per product, in every order that isn't cancelled (drafts too, so ops
    /// can plan before the cut-off). Supply uses it to suggest allocations.
    /// </summary>
    Task<List<ProductDemandInfo>> GetDemandAsync(Guid cycleId, CancellationToken cancellationToken);

    /// <summary>Orders put on hold since <paramref name="since"/> that are still on hold (Notifications: "please pay").</summary>
    Task<List<HeldOrderInfo>> ListHeldSinceAsync(DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Orders still on hold whose hold ends between now and <paramref name="endsBefore"/> (Notifications: "pay now").</summary>
    Task<List<HeldOrderInfo>> ListHeldEndingBeforeAsync(DateTimeOffset endsBefore, CancellationToken cancellationToken);

    /// <summary>Orders locked (final) since <paramref name="since"/> (Notifications: "order confirmed").</summary>
    Task<List<ConfirmedOrderInfo>> ListLockedSinceAsync(DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>
    /// Draft orders with products whose cut-off is after <paramref name="from"/> and at or before <paramref name="to"/>
    /// (Notifications: cut-off reminder).
    /// </summary>
    Task<List<ClosingOrderInfo>> ListDraftsClosingAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);
}

/// <summary>How much of one product buyers ordered in a cycle.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="NameBn">Product name in Bangla.</param>
/// <param name="NameEn">Product name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Quantity">Units ordered, all orders together.</param>
public record ProductDemandInfo(Guid ProductId, string NameBn, string NameEn, string Unit, decimal Quantity);

/// <summary>An order that became final.</summary>
/// <param name="OrderId">Order id.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="Total">The order total (BDT).</param>
public record ConfirmedOrderInfo(Guid OrderId, Guid OrganizationId, decimal Total);

/// <summary>A draft order whose cut-off is close.</summary>
/// <param name="OrderId">Order id.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="Total">The order total so far (BDT).</param>
/// <param name="CutoffAt">When it becomes final (UTC).</param>
/// <param name="AmountMissing">For a prepaid buyer: what to add to the wallet so the order isn't held at the cut-off (BDT); 0 if covered or on credit.</param>
public record ClosingOrderInfo(Guid OrderId, Guid OrganizationId, decimal Total, DateTimeOffset CutoffAt, decimal AmountMissing);

/// <summary>An order waiting for a prepaid buyer's payment.</summary>
/// <param name="OrderId">Order id.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="AmountMissing">What the buyer still has to add to the wallet right now (BDT); 0 if already paid.</param>
/// <param name="HoldUntil">When it is cancelled unless the wallet covers it (UTC).</param>
public record HeldOrderInfo(Guid OrderId, Guid OrganizationId, decimal AmountMissing, DateTimeOffset HoldUntil);

/// <summary>A locked order, as other business areas see it.</summary>
/// <param name="Id">Order id.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="DeliverySlot">When on delivery day the buyer wants it.</param>
/// <param name="Lines">What was ordered.</param>
public record LockedOrderInfo(Guid Id, Guid OrganizationId, DeliverySlot DeliverySlot, List<OrderLineInfo> Lines);

/// <summary>One product in a locked order.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="NameBn">Product name in Bangla.</param>
/// <param name="NameEn">Product name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Quantity">How many units.</param>
/// <param name="UnitPrice">The buyer price per unit (BDT).</param>
public record OrderLineInfo(Guid ProductId, string NameBn, string NameEn, string Unit, decimal Quantity, decimal UnitPrice);
