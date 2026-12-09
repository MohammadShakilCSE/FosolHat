namespace FosolHat.Domain.Catalog;

/// <summary>A price list is prepared as a Draft and then published. Published prices never change.</summary>
public enum PriceListStatus
{
    Draft,
    Published,
}
