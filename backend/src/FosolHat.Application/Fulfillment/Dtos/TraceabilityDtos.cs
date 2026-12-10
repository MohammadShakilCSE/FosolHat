namespace FosolHat.Application.Fulfillment.Dtos;

/// <summary>Where the products of a delivery came from: the farmers who brought each product to the delivery's hub that week.</summary>
/// <param name="DeliveryId">The delivery.</param>
/// <param name="HubId">The hub that packed it, or null if none was chosen (then no farmers can be found).</param>
/// <param name="Products">One per product of the delivery, in the order of the delivery's lines.</param>
public record DeliverySourcesDto(Guid DeliveryId, Guid? HubId, List<ProductSourcesDto> Products);

/// <summary>The farmers one product of a delivery can have come from.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="ProductNameBn">Name in Bangla.</param>
/// <param name="ProductNameEn">Name in English.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Farmers">
/// The farmers whose produce was accepted at the hub that week, largest quantity first. One farmer: the product
/// certainly came from them. Several: it came from one or more of them (crates aren't linked to weighings).
/// Empty: nothing was weighed for it at that hub (e.g. bought elsewhere).
/// </param>
public record ProductSourcesDto(Guid ProductId, string ProductNameBn, string ProductNameEn, string Unit, List<HarvestSourceDto> Farmers);

/// <summary>One farmer's accepted harvest of a product at the hub that week.</summary>
/// <param name="FarmerId">The farmer.</param>
/// <param name="FarmerName">The farmer's name.</param>
/// <param name="FarmerPhone">The farmer's phone number.</param>
/// <param name="Village">The farmer's village.</param>
/// <param name="GradeAQuantity">Accepted as grade A.</param>
/// <param name="GradeBQuantity">Accepted as grade B.</param>
/// <param name="LastWeighedAt">When the latest weighing was logged (UTC).</param>
/// <param name="AllocationId">The farmer's allocation (with <paramref name="PhotoHarvestLogId"/>, opens the harvest photo).</param>
/// <param name="PhotoHarvestLogId">The latest weighing with a photo of the produce, or null.</param>
public record HarvestSourceDto(
    Guid FarmerId,
    string FarmerName,
    string FarmerPhone,
    string Village,
    decimal GradeAQuantity,
    decimal GradeBQuantity,
    DateTimeOffset LastWeighedAt,
    Guid AllocationId,
    Guid? PhotoHarvestLogId);
