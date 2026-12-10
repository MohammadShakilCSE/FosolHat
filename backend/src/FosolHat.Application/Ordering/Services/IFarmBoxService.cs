using FosolHat.Application.Ordering.Dtos;

namespace FosolHat.Application.Ordering.Services;

/// <summary>Buyers look at farm boxes and manage their organization's subscription.</summary>
public interface IFarmBoxService
{
    /// <summary>
    /// The offered boxes, cheapest first, each with its contents in the cycle once ops have sent them. Without a cycle:
    /// the cycle taking orders with the earliest cut-off (no contents when none is taking orders).
    /// </summary>
    Task<List<PublicFarmBoxDto>> GetBoxesAsync(Guid? cycleId, CancellationToken cancellationToken);

    /// <summary>The organization's subscription. Throws 404 <c>farm_box_subscription.none</c>, 409 <c>order.no_organization</c>.</summary>
    Task<FarmBoxSubscriptionDto> GetMineAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Subscribes the organization to a box, or switches to another one. Throws 404 <c>farm_box.not_found</c>;
    /// 409 <c>farm_box.inactive</c>, <c>farm_box_subscription.has_standing_order</c>, <c>order.no_organization</c>.
    /// </summary>
    Task<FarmBoxSubscriptionDto> SubscribeAsync(SubscribeFarmBoxRequest request, CancellationToken cancellationToken);

    /// <summary>Pauses the subscription. Throws 404 <c>farm_box_subscription.none</c>.</summary>
    Task<FarmBoxSubscriptionDto> PauseAsync(CancellationToken cancellationToken);

    /// <summary>Resumes the subscription. Throws 404 <c>farm_box_subscription.none</c>.</summary>
    Task<FarmBoxSubscriptionDto> ResumeAsync(CancellationToken cancellationToken);

    /// <summary>Ends the subscription. Orders already created stay. Throws 404 <c>farm_box_subscription.none</c>.</summary>
    Task CancelAsync(CancellationToken cancellationToken);
}
