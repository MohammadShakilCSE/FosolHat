namespace FosolHat.Application.Fulfillment.Interfaces;

/// <summary>
/// Where the drivers' proof-of-delivery photos are kept. They show the buyer's door, so they are private: never
/// served as public files. The API reads them and checks who is asking.
/// </summary>
public interface IDeliveryPhotoStorage
{
    /// <summary>Saves a photo and returns its file name.</summary>
    /// <param name="deliveryId">The delivery (part of the file name).</param>
    /// <param name="content">The image bytes, already checked by <see cref="Common.ImageFormat"/>.</param>
    /// <param name="extension">".jpg", ".png" or ".webp".</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    Task<string> SaveAsync(Guid deliveryId, byte[] content, string extension, CancellationToken cancellationToken);

    /// <summary>The photo's bytes, or null when the file is gone.</summary>
    Task<byte[]?> ReadAsync(string fileName, CancellationToken cancellationToken);

    /// <summary>Deletes a photo that was replaced. Does nothing when the file is already gone.</summary>
    Task DeleteAsync(string fileName, CancellationToken cancellationToken);
}
