namespace FosolHat.Application.Supply.Interfaces;

/// <summary>
/// Where the hub agents' photos of weighed produce are kept. They are kept private (only the hub's agents and ops see
/// them): the API reads them and checks who is asking.
/// </summary>
public interface IHarvestPhotoStorage
{
    /// <summary>Saves a photo and returns its file name.</summary>
    /// <param name="harvestLogId">The weighing (part of the file name).</param>
    /// <param name="content">The image bytes, already checked by <see cref="Common.ImageFormat"/>.</param>
    /// <param name="extension">".jpg", ".png" or ".webp".</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    Task<string> SaveAsync(Guid harvestLogId, byte[] content, string extension, CancellationToken cancellationToken);

    /// <summary>The photo's bytes, or null when the file is gone.</summary>
    Task<byte[]?> ReadAsync(string fileName, CancellationToken cancellationToken);

    /// <summary>Deletes a photo that was replaced. Does nothing when the file is already gone.</summary>
    Task DeleteAsync(string fileName, CancellationToken cancellationToken);
}
