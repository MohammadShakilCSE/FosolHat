using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Services;

/// <summary>Checks, saves and loads photos of weighed produce. Shared by the field and the admin service.</summary>
public class HarvestPhotos
{
    private readonly IHarvestPhotoStorage _photoStorage;

    public HarvestPhotos(IHarvestPhotoStorage photoStorage)
    {
        _photoStorage = photoStorage;
    }

    /// <summary>
    /// Checks an uploaded photo and saves it. Returns the file name. Throws BadRequestException
    /// (harvest_log.photo_too_large, harvest_log.photo_invalid).
    /// </summary>
    public async Task<string> SaveUploadAsync(Guid harvestLogId, Stream photo, CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        await photo.CopyToAsync(memory, cancellationToken);

        if (memory.Length > ImageFormat.MaxSizeInBytes)
        {
            throw new BadRequestException("harvest_log.photo_too_large", "The photo must be 5 MB or smaller.");
        }

        var content = memory.ToArray();
        var extension = ImageFormat.DetectExtension(content);
        if (extension == null)
        {
            throw new BadRequestException("harvest_log.photo_invalid", "The photo must be a JPEG, PNG or WebP image.");
        }

        return await _photoStorage.SaveAsync(harvestLogId, content, extension, cancellationToken);
    }

    /// <summary>Deletes a replaced photo (null = nothing to delete).</summary>
    public async Task DeleteAsync(string? fileName, CancellationToken cancellationToken)
    {
        if (fileName != null)
        {
            await _photoStorage.DeleteAsync(fileName, cancellationToken);
        }
    }

    /// <summary>
    /// The photo of one of the allocation's weighings. Throws NotFoundException (harvest_log.not_found, harvest_log.no_photo).
    /// </summary>
    public async Task<HarvestPhoto> LoadAsync(Allocation allocation, Guid harvestLogId, CancellationToken cancellationToken)
    {
        var log = allocation.HarvestLogs.FirstOrDefault(l => l.Id == harvestLogId);
        if (log == null)
        {
            throw new NotFoundException("harvest_log.not_found", "This weighing isn't part of this allocation.");
        }

        if (log.PhotoFileName == null)
        {
            throw new NotFoundException("harvest_log.no_photo", "This weighing has no photo.");
        }

        var content = await _photoStorage.ReadAsync(log.PhotoFileName, cancellationToken);
        if (content == null)
        {
            throw new NotFoundException("harvest_log.no_photo", "The photo of this weighing could not be found.");
        }

        return new HarvestPhoto(content, ContentTypeFor(log.PhotoFileName));
    }

    private static string ContentTypeFor(string fileName)
    {
        if (fileName.EndsWith(".png"))
        {
            return "image/png";
        }
        if (fileName.EndsWith(".webp"))
        {
            return "image/webp";
        }
        return "image/jpeg";
    }
}
