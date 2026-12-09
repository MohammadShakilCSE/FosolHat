using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Dtos;

/// <summary>An organization's standing order: what it wants every week.</summary>
/// <param name="Id">Standing order id.</param>
/// <param name="OrganizationId">The buyer organization it belongs to.</param>
/// <param name="IsPaused">True while paused: no orders are created from it.</param>
/// <param name="Lines">The products and quantities, by English name.</param>
/// <param name="CreatedAt">When it was first saved (UTC).</param>
/// <param name="UpdatedAt">When it last changed (UTC).</param>
public record StandingOrderDto(
    Guid Id, Guid OrganizationId, bool IsPaused, List<StandingOrderLineDto> Lines, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
    public static StandingOrderDto From(StandingOrder standingOrder)
    {
        var lines = new List<StandingOrderLineDto>();
        foreach (var line in standingOrder.Lines.OrderBy(line => line.ProductNameEn))
        {
            lines.Add(new StandingOrderLineDto(line.ProductId, line.ProductNameBn, line.ProductNameEn, line.Unit, line.Quantity));
        }

        return new StandingOrderDto(
            standingOrder.Id, standingOrder.OrganizationId, standingOrder.IsPaused, lines, standingOrder.CreatedAt, standingOrder.UpdatedAt);
    }
}

/// <summary>One product in a standing order. There is no price: each week's order uses that week's price.</summary>
/// <param name="ProductId">Product id.</param>
/// <param name="ProductNameBn">Name in Bangla, as it was when saved.</param>
/// <param name="ProductNameEn">Name in English, as it was when saved.</param>
/// <param name="Unit">"Kg", "Piece" or "Dozen".</param>
/// <param name="Quantity">How many units every week.</param>
public record StandingOrderLineDto(Guid ProductId, string ProductNameBn, string ProductNameEn, string Unit, decimal Quantity);
