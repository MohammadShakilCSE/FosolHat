namespace FosolHat.Domain.Fulfillment;

/// <summary>The buyer organization a <see cref="Delivery"/> goes to, copied in when it is created.</summary>
/// <param name="OrganizationId">Organization id (Identity).</param>
/// <param name="Name">Business or household name.</param>
/// <param name="ContactPhone">Who to call on arrival.</param>
/// <param name="DeliveryAddress">Where to deliver.</param>
/// <param name="Area">The area, e.g. "Dhanmondi".</param>
public record DeliveryBuyer(Guid OrganizationId, string Name, string ContactPhone, string DeliveryAddress, string Area);
