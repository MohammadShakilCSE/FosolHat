namespace FosolHat.Application.Support.Interfaces;

/// <summary>
/// Where complaint photos are kept. They are private (only the buyer and ops may see them), so unlike product photos
/// they are never served as public files: the API reads them and checks who is asking.
/// </summary>
public interface IComplaintPhotoStorage
{
    /// <summary>Saves a photo and returns its file name.</summary>
    /// <param name="complaintId">The complaint (part of the file name).</param>
    /// <param name="content">The image bytes, already checked by <see cref="Common.ImageFormat"/>.</param>
    /// <param name="extension">".jpg", ".png" or ".webp".</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    Task<string> SaveAsync(Guid complaintId, byte[] content, string extension, CancellationToken cancellationToken);

    /// <summary>The photo's bytes, or null when the file is gone.</summary>
    Task<byte[]?> ReadAsync(string fileName, CancellationToken cancellationToken);
}
