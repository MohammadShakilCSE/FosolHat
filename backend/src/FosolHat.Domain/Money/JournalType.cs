namespace FosolHat.Domain.Money;

/// <summary>Why money moved. Each type always moves money between the same two kinds of account.</summary>
public enum JournalType
{
    /// <summary>A buyer paid money into their wallet: PaymentsReceived → BuyerWallet.</summary>
    TopUp,

    /// <summary>A delivered order was charged: BuyerWallet → Sales. Reference: the delivery.</summary>
    DeliveryCharge,

    /// <summary>A farmer was paid for a week's harvest: PaymentsSent → FarmerPurchases. Reference: the payout.</summary>
    FarmerPayout,

    /// <summary>Ops corrected a wallet by hand (either direction): Adjustments ↔ BuyerWallet.</summary>
    Adjustment,

    /// <summary>Ops credited a buyer's complaint: Refunds → BuyerWallet. Reference: the complaint.</summary>
    ComplaintCredit,
}
