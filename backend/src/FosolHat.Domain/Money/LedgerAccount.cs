namespace FosolHat.Domain.Money;

/// <summary>
/// The kinds of ledger account. An account is a kind plus, for buyers and farmers, the owner's id.
/// Every journal's entries add up to 0, so money always comes from one account and goes to another.
/// </summary>
public enum LedgerAccount
{
    /// <summary>A buyer organization's wallet (owner: the organization). Positive = money the buyer has with us; negative = the buyer owes us.</summary>
    BuyerWallet,

    /// <summary>Money received from buyers (cash, bKash, bank). Goes down by every taka received, so its balance is minus the total received.</summary>
    PaymentsReceived,

    /// <summary>What buyers were charged for delivered food. Positive = total sales.</summary>
    Sales,

    /// <summary>What we paid a farmer for their harvest (owner: the farmer). Positive = total bought from them.</summary>
    FarmerPurchases,

    /// <summary>Money sent to farmers. Goes down by every taka paid out.</summary>
    PaymentsSent,

    /// <summary>The other side of manual corrections made by ops.</summary>
    Adjustments,

    /// <summary>Money given back to buyers for complaints. Goes down by every taka credited.</summary>
    Refunds,
}
