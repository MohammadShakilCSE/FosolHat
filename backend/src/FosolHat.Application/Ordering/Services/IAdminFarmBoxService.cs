using FosolHat.Application.Ordering.Dtos;

namespace FosolHat.Application.Ordering.Services;

/// <summary>Ops manage farm boxes and choose each week's contents.</summary>
public interface IAdminFarmBoxService
{
    /// <summary>Every box (offered or not), cheapest first, with its number of active subscribers.</summary>
    Task<List<FarmBoxDto>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>Creates an offered box. Throws 409 <c>farm_box.invalid_price</c>.</summary>
    Task<FarmBoxDto> CreateAsync(SaveFarmBoxRequest request, CancellationToken cancellationToken);

    /// <summary>Changes names, descriptions and price. Throws 404 <c>farm_box.not_found</c>, 409 <c>farm_box.invalid_price</c>.</summary>
    Task<FarmBoxDto> UpdateAsync(Guid farmBoxId, SaveFarmBoxRequest request, CancellationToken cancellationToken);

    /// <summary>Stops offering the box: no new subscribers, no new orders. Throws 404 <c>farm_box.not_found</c>.</summary>
    Task DeactivateAsync(Guid farmBoxId, CancellationToken cancellationToken);

    /// <summary>Offers the box again. Throws 404 <c>farm_box.not_found</c>.</summary>
    Task ActivateAsync(Guid farmBoxId, CancellationToken cancellationToken);

    /// <summary>
    /// The box's contents in a cycle (empty if not started), priced at the cycle's Dhaka prices.
    /// Throws 404 <c>farm_box.not_found</c>, <c>cycle.not_found</c>.
    /// </summary>
    Task<FarmBoxWeekDto> GetWeekAsync(Guid farmBoxId, Guid cycleId, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the box's contents in a cycle. Throws 404 <c>farm_box.not_found</c>, <c>cycle.not_found</c>;
    /// 409 <c>farm_box_week.cycle_closed</c>, <c>farm_box.product_not_priced</c>, <c>farm_box_week.already_sent</c>,
    /// <c>farm_box_week.too_many_items</c>, <c>farm_box_week.duplicate_product</c>, <c>farm_box_item.invalid_quantity</c>,
    /// <c>farm_box_item.whole_units_only</c>.
    /// </summary>
    Task<FarmBoxWeekDto> SaveWeekAsync(Guid farmBoxId, Guid cycleId, SaveFarmBoxWeekRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Sends the week's contents to subscribers: their orders are created within a minute, and the contents can't change
    /// any more. Throws 404 <c>farm_box.not_found</c>, <c>cycle.not_found</c>; 409 <c>farm_box.inactive</c>,
    /// <c>farm_box_week.cycle_closed</c>, <c>farm_box_week.empty</c>, <c>farm_box_week.already_sent</c>.
    /// </summary>
    Task<FarmBoxWeekDto> SendWeekAsync(Guid farmBoxId, Guid cycleId, CancellationToken cancellationToken);
}
