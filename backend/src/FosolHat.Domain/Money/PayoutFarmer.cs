namespace FosolHat.Domain.Money;

/// <summary>A farmer to pay in a <see cref="PayoutBatch"/>, as Supply reported it when the batch was built.</summary>
/// <param name="FarmerId">Farmer id (Supply).</param>
/// <param name="Name">The farmer's name.</param>
/// <param name="PhoneNumber">The farmer's phone number.</param>
/// <param name="BkashNumber">Where to send the money; null = paid in cash at the hub.</param>
/// <param name="HubName">The farmer's hub.</param>
/// <param name="Amount">What the farmer earned that week (BDT).</param>
public record PayoutFarmer(Guid FarmerId, string Name, string PhoneNumber, string? BkashNumber, string HubName, decimal Amount);
