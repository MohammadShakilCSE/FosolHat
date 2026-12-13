using FosolHat.Application.Common;
using FosolHat.Application.Support.Dtos;
using FosolHat.Application.Support.Interfaces;
using FosolHat.Domain.Support;

namespace FosolHat.Application.Support.Services;

/// <summary>Checks and loads complaint photos. Shared by the buyer and the admin service.</summary>
public class ComplaintPhotoReader
{
    private readonly IComplaintPhotoStorage _photoStorage;
    private readonly IImageSanitizer _imageSanitizer;

    public ComplaintPhotoReader(IComplaintPhotoStorage photoStorage, IImageSanitizer imageSanitizer)
    {
        _photoStorage = photoStorage;
        _imageSanitizer = imageSanitizer;
    }

    /// <summary>Reads an uploaded photo and returns its bytes and extension, or throws BadRequestException.</summary>
    public async Task<(byte[] Content, string Extension)> ReadUploadAsync(Stream photo, CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        await photo.CopyToAsync(memory, cancellationToken);

        if (memory.Length > ImageFormat.MaxSizeInBytes)
        {
            throw new BadRequestException("complaint.photo_too_large", "The photo must be 5 MB or smaller.");
        }

        // Only a clean copy is saved: no hidden content, no GPS position from the phone.
        var cleanImage = _imageSanitizer.Clean(memory.ToArray());
        if (cleanImage == null)
        {
            throw new BadRequestException("complaint.photo_invalid", "The photo must be a JPEG, PNG or WebP image.");
        }

        return (cleanImage.Content, cleanImage.Extension);
    }

    /// <summary>The complaint's photo, or NotFoundException (complaint.no_photo).</summary>
    public async Task<ComplaintPhoto> LoadAsync(Complaint complaint, CancellationToken cancellationToken)
    {
        if (complaint.PhotoFileName == null)
        {
            throw new NotFoundException("complaint.no_photo", "This complaint has no photo.");
        }

        var content = await _photoStorage.ReadAsync(complaint.PhotoFileName, cancellationToken);
        if (content == null)
        {
            throw new NotFoundException("complaint.no_photo", "The photo of this complaint could not be found.");
        }

        return new ComplaintPhoto(content, ContentTypeFor(complaint.PhotoFileName));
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
