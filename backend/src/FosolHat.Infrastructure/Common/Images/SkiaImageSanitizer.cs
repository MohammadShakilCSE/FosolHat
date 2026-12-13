using FosolHat.Application.Common;
using SkiaSharp;

namespace FosolHat.Infrastructure.Common.Images;

/// <summary>
/// <see cref="IImageSanitizer"/> with SkiaSharp: decodes the photo, turns it upright and encodes it again.
/// </summary>
public class SkiaImageSanitizer : IImageSanitizer
{
    // 40 megapixels is more than any phone photo. A small file can claim to be 100,000 × 100,000 pixels and use up
    // all the server's memory when decoded, so the size is checked before decoding.
    public const long MaxPixels = 40_000_000;

    // Good quality for photos at about a third of the size of quality 100.
    private const int Quality = 85;

    public CleanImage? Clean(byte[] content)
    {
        // Only the three formats we promise. (Skia could also read GIF, BMP, ... which we don't want.)
        var extension = ImageFormat.DetectExtension(content);
        if (extension == null)
        {
            return null;
        }

        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data);
        if (codec == null)
        {
            return null; // starts like an image, but isn't one
        }

        var width = codec.Info.Width;
        var height = codec.Info.Height;
        if (width <= 0 || height <= 0 || (long)width * height > MaxPixels)
        {
            return null;
        }

        var alphaType = codec.Info.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Premul;
        var pixelInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, alphaType);
        using var decoded = new SKBitmap(pixelInfo);
        var result = codec.GetPixels(pixelInfo, decoded.GetPixels());
        if (result != SKCodecResult.Success)
        {
            return null; // damaged or cut-off file
        }

        using var upright = TurnUpright(decoded, codec.EncodedOrigin);
        using var image = SKImage.FromBitmap(upright);
        using var encoded = image.Encode(ToSkiaFormat(extension), Quality);
        if (encoded == null)
        {
            return null;
        }

        return new CleanImage(encoded.ToArray(), extension);
    }

    private static SKEncodedImageFormat ToSkiaFormat(string extension)
    {
        if (extension == ".png")
        {
            return SKEncodedImageFormat.Png;
        }

        if (extension == ".webp")
        {
            return SKEncodedImageFormat.Webp;
        }

        return SKEncodedImageFormat.Jpeg;
    }

    // Phones store photos as the sensor saw them and write "turn me 90° to the right" (the EXIF orientation) next to
    // them. The metadata is about to be dropped, so the turn must be applied to the pixels now, or photos come out
    // sideways. Each matrix maps a point (x, y) of the stored picture to where it belongs in the upright one.
    private static SKBitmap TurnUpright(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        float width = bitmap.Width;
        float height = bitmap.Height;

        SKMatrix matrix;
        switch (origin)
        {
            case SKEncodedOrigin.TopRight: // mirrored left to right
                matrix = new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1);
                break;
            case SKEncodedOrigin.BottomRight: // upside down
                matrix = new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1);
                break;
            case SKEncodedOrigin.BottomLeft: // mirrored top to bottom
                matrix = new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1);
                break;
            case SKEncodedOrigin.LeftTop: // mirrored along the diagonal
                matrix = new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1);
                break;
            case SKEncodedOrigin.RightTop: // turn 90° to the right (most phone photos taken upright)
                matrix = new SKMatrix(0, -1, height, 1, 0, 0, 0, 0, 1);
                break;
            case SKEncodedOrigin.RightBottom: // turned and mirrored
                matrix = new SKMatrix(0, -1, height, -1, 0, width, 0, 0, 1);
                break;
            case SKEncodedOrigin.LeftBottom: // turn 90° to the left
                matrix = new SKMatrix(0, 1, 0, -1, 0, width, 0, 0, 1);
                break;
            default: // already upright
                matrix = SKMatrix.Identity;
                break;
        }

        // A quarter turn swaps width and height.
        var swapsSides = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var uprightWidth = swapsSides ? bitmap.Height : bitmap.Width;
        var uprightHeight = swapsSides ? bitmap.Width : bitmap.Height;

        var upright = new SKBitmap(new SKImageInfo(uprightWidth, uprightHeight, bitmap.ColorType, bitmap.AlphaType));
        using var canvas = new SKCanvas(upright);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(bitmap, 0, 0, SKSamplingOptions.Default);
        return upright;
    }
}
