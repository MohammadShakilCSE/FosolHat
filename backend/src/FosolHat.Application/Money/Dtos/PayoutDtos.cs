using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Dtos;

/// <summary>Paying farmers for one week's harvest.</summary>
/// <param name="Id">Batch id.</param>
/// <param name="CycleId">The cycle (week).</param>
/// <param name="CycleName">E.g. "Main · 5 Dec 2026", or null if the cycle is gone.</param>
/// <param name="Status">Draft or Paid.</param>
/// <param name="Total">Sum of the payouts (BDT).</param>
/// <param name="Payouts">One per farmer, by hub and name.</param>
/// <param name="CreatedAt">When it was built (UTC).</param>
/// <param name="PaidAt">When it was marked paid (UTC), or null.</param>
public record PayoutBatchDto(
    Guid Id,
    Guid CycleId,
    string? CycleName,
    PayoutBatchStatus Status,
    decimal Total,
    List<PayoutDto> Payouts,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PaidAt)
{
    public static PayoutBatchDto From(PayoutBatch batch, string? cycleName)
    {
        var payouts = new List<PayoutDto>();
        foreach (var payout in batch.Payouts.OrderBy(p => p.HubName).ThenBy(p => p.FarmerName))
        {
            payouts.Add(new PayoutDto(
                payout.Id, payout.FarmerId, payout.FarmerName, payout.PhoneNumber, payout.BkashNumber, payout.HubName, payout.Amount));
        }

        return new PayoutBatchDto(batch.Id, batch.CycleId, cycleName, batch.Status, batch.Total, payouts, batch.CreatedAt, batch.PaidAt);
    }
}

/// <summary>What one farmer gets.</summary>
/// <param name="Id">Payout id.</param>
/// <param name="FarmerId">The farmer.</param>
/// <param name="FarmerName">Name when the batch was built.</param>
/// <param name="PhoneNumber">Phone number.</param>
/// <param name="BkashNumber">Where to send it; null = cash at the hub.</param>
/// <param name="HubName">The farmer's hub.</param>
/// <param name="Amount">BDT.</param>
public record PayoutDto(Guid Id, Guid FarmerId, string FarmerName, string PhoneNumber, string? BkashNumber, string HubName, decimal Amount);

/// <summary>Builds the payout batch for a week from its weighed harvest.</summary>
/// <param name="CycleId">The cycle (week).</param>
public record CreatePayoutBatchRequest([Required] Guid CycleId);
