namespace FosolHat.Domain.Fulfillment;

/// <summary>A GPS position (degrees), as the driver's phone reports it.</summary>
/// <param name="Latitude">-90 (south pole) to 90 (north pole). Dhaka is about 23.8.</param>
/// <param name="Longitude">-180 to 180. Dhaka is about 90.4.</param>
public record DeliveryLocation(decimal Latitude, decimal Longitude)
{
    /// <summary>True when both numbers are inside their range.</summary>
    public bool IsValid()
    {
        return Latitude >= -90 && Latitude <= 90 && Longitude >= -180 && Longitude <= 180;
    }
}
