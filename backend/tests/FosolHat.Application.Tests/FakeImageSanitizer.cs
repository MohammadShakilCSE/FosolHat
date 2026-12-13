using FosolHat.Application.Common;

namespace FosolHat.Application.Tests;

// Stands in for the SkiaSharp sanitizer (tested in FosolHat.Infrastructure.Tests): accepts any bytes that start like a
// JPEG, PNG or WebP and returns them unchanged, so service tests don't need real images.
public class FakeImageSanitizer : IImageSanitizer
{
    public CleanImage? Clean(byte[] content)
    {
        var extension = ImageFormat.DetectExtension(content);
        if (extension == null)
        {
            return null;
        }

        return new CleanImage(content, extension);
    }
}
