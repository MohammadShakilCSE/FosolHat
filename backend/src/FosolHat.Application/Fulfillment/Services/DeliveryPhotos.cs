using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Domain.Fulfillment;

namespace FosolHat.Application.Fulfillment.Services;

/// <summary>Checks, saves and loads proof-of-delivery photos. Shared by the driver and the admin service.</summary>
public class DeliveryPhotos
{
    private readonly IDeliveryPhotoStorage _photoStorage;

    public DeliveryPhotos(IDeliveryPhotoStorage photoStorage)
    {
        _photoStorage = photoStorage;
    }

    /// <summary>
    /// Checks an uploaded photo and saves it. Returns the file name. Throws BadRequestException
    /// (delivery.photo_too_large, delivery.photo_invalid).
    /// </summary>
    public async Task<string> SaveUploadAsync(Guid deliveryId, Stream photo, CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        await photo.CopyToAsync(memory, cancellationToken);

        if (memory.Length > ImageFormat.MaxSizeInBytes)
        {
            throw new BadRequestException("delivery.photo_too_large", "The photo must be 5 MB or smaller.");
        }

        var content = memory.ToArray();
        var extension = ImageFormat.DetectExtension(content);
        if (extension == null)
        {
            throw new BadRequestException("delivery.photo_invalid", "The photo must be a JPEG, PNG or WebP image.");
        }

        return await _photoStorage.SaveAsync(deliveryId, content, extension, cancellationToken);
    }

    /// <summary>Deletes a replaced photo (null = nothing to delete).</summary>
    public async Task DeleteAsync(string? fileName, CancellationToken cancellationToken)
    {
        if (fileName != null)
        {
            await _photoStorage.DeleteAsync(fileName, cancellationToken);
        }
    }

    /// <summary>The delivery's photo, or NotFoundException (delivery.no_photo).</summary>
    public async Task<DeliveryPhoto> LoadAsync(Delivery delivery, CancellationToken cancellationToken)
    {
        if (delivery.ProofPhotoFileName == null)
        {
            throw new NotFoundException("delivery.no_photo", "This delivery has no photo.");
        }

        var content = await _photoStorage.ReadAsync(delivery.ProofPhotoFileName, cancellationToken);
        if (content == null)
        {
            throw new NotFoundException("delivery.no_photo", "The photo of this delivery could not be found.");
        }

        return new DeliveryPhoto(content, ContentTypeFor(delivery.ProofPhotoFileName));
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
