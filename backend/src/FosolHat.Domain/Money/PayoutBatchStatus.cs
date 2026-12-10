namespace FosolHat.Domain.Money;

/// <summary>Where a payout batch is.</summary>
public enum PayoutBatchStatus
{
    /// <summary>Built from the harvest; ops check it, download the CSV and pay. Can still be deleted and built again.</summary>
    Draft,

    /// <summary>Ops paid every farmer in it. Final: the payouts are in the ledger.</summary>
    Paid,
}
