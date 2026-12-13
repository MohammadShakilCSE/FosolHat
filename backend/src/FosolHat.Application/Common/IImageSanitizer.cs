namespace FosolHat.Application.Common;

/// <summary>
/// Makes a clean copy of an uploaded photo (product, complaint, harvest and delivery photos).
/// </summary>
/// <remarks>
/// Checking the first bytes (<see cref="ImageFormat.DetectExtension"/>) only tells what a file claims to be: a file can
/// start like a JPEG and hide a web page after it. So the photo is decoded and drawn again, and only the new pixels are
/// saved. That also drops all metadata, such as the GPS position a phone writes into every photo it takes.
/// </remarks>
public interface IImageSanitizer
{
    /// <summary>
    /// Returns a clean copy of the photo in the same format (JPEG, PNG or WebP), turned upright the way the phone
    /// meant it. Null when the bytes are not a complete JPEG, PNG or WebP image, or the image is unreasonably large.
    /// </summary>
    CleanImage? Clean(byte[] content);
}

/// <summary>A photo after <see cref="IImageSanitizer.Clean"/>.</summary>
/// <param name="Content">The new image bytes, without any metadata.</param>
/// <param name="Extension">".jpg", ".png" or ".webp".</param>
public record CleanImage(byte[] Content, string Extension);
