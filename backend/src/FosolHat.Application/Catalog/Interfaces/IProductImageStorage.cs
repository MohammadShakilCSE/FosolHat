using FosolHat.Application.Common;

namespace FosolHat.Application.Catalog.Interfaces;

/// <summary>
/// Where product photos are kept. In development they are files in a folder served by the API
/// (<c>LocalProductImageStorage</c> in Infrastructure); in production this can become object storage without
/// changing the services.
/// </summary>
public interface IProductImageStorage
{
    /// <summary>
    /// Saves a photo and returns its file name. Every upload gets a new name, so browsers never show an old,
    /// cached photo after it was replaced.
    /// </summary>
    /// <param name="productId">The product the photo belongs to (part of the file name, for people looking at the folder).</param>
    /// <param name="content">The image bytes, already checked by <see cref="ImageFormat"/>.</param>
    /// <param name="extension">".jpg", ".png" or ".webp".</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    Task<string> SaveAsync(Guid productId, byte[] content, string extension, CancellationToken cancellationToken);

    /// <summary>Deletes a photo. Does nothing when it is already gone.</summary>
    Task DeleteAsync(string fileName, CancellationToken cancellationToken);

    /// <summary>The full address browsers load the photo from.</summary>
    string GetUrl(string fileName);
}
