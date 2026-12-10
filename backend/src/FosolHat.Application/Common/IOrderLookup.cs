namespace FosolHat.Application.Common;

/// <summary>
/// Read-only facts about buyers' orders, for business areas other than Ordering (Fulfillment: what to pack and deliver; Notifications: orders waiting for payment).
/// Implemented by the Ordering area in Infrastructure.
/// </summary>
public interface IOrderLookup
{
    /// <summary>The cycle's locked orders (final after the cut-off), with their lines.</summary>
    Task<List<LockedOrderInfo>> ListLockedAsync(Guid cycleId, CancellationToken cancellationToken);

    /// <summary>Orders put on hold since <paramref name="since"/> that are still on hold (Notifications: "please pay").</summary>
    Task<List<HeldOrderInfo>> ListHeldSinceAsync(DateTimeOffset since, CancellationToken cancellationToken);
}

/// <summary>An order waiting for a prepaid buyer's payment.</summary>
/// <param name="OrderId">Order id.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="AmountMissing">What the buyer still has to add to the wallet right now (BDT); 0 if already paid.</param>
/// <param name="HoldUntil">When it is cancelled unless the wallet covers it (UTC).</param>
public record HeldOrderInfo(Guid OrderId, Guid OrganizationId, decimal AmountMissing, DateTimeOffset HoldUntil);

/// <summary>A locked order, as other business areas see it.</summary>
/// <param name="Id">Order id.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="Lines">What was ordered.</param>
public record LockedOrderInfo(Guid Id, Guid OrganizationId, List<OrderLineInfo> Lines);

/// <summary>One product in a locked order.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="NameBn">Product name in Bangla.</param>
/// <param name="NameEn">Product name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Quantity">How many units.</param>
/// <param name="UnitPrice">The buyer price per unit (BDT).</param>
public record OrderLineInfo(Guid ProductId, string NameBn, string NameEn, string Unit, decimal Quantity, decimal UnitPrice);
