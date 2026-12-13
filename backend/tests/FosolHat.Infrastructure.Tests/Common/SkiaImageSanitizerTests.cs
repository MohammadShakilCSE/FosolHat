using System.Text;
using FosolHat.Infrastructure.Common.Images;
using SkiaSharp;
using Xunit;

namespace FosolHat.Infrastructure.Tests.Common;

public class SkiaImageSanitizerTests
{
    private readonly SkiaImageSanitizer _sanitizer = new();

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg, ".jpg")]
    [InlineData(SKEncodedImageFormat.Png, ".png")]
    [InlineData(SKEncodedImageFormat.Webp, ".webp")]
    public void A_real_photo_comes_back_as_a_clean_copy_in_the_same_format(SKEncodedImageFormat format, string extension)
    {
        var photo = RedLeftBlueRight(40, 20, format);

        var cleanImage = _sanitizer.Clean(photo);

        Assert.NotNull(cleanImage);
        Assert.Equal(extension, cleanImage.Extension);
        using var decoded = SKBitmap.Decode(cleanImage.Content);
        Assert.Equal(40, decoded.Width);
        Assert.Equal(20, decoded.Height);
    }

    [Fact]
    public void A_file_that_only_starts_like_a_jpeg_is_refused()
    {
        var polyglot = Concat([0xFF, 0xD8, 0xFF, 0xE0], Encoding.ASCII.GetBytes("<html><script>alert(1)</script></html>"));

        Assert.Null(_sanitizer.Clean(polyglot));
    }

    [Fact]
    public void Anything_hidden_after_the_picture_is_dropped()
    {
        var photo = RedLeftBlueRight(40, 20, SKEncodedImageFormat.Jpeg);
        var withHiddenPage = Concat(photo, Encoding.ASCII.GetBytes("<script>alert(document.cookie)</script>"));

        var cleanImage = _sanitizer.Clean(withHiddenPage);

        Assert.NotNull(cleanImage);
        Assert.DoesNotContain("<script>", Encoding.ASCII.GetString(cleanImage.Content));
    }

    [Fact]
    public void Text_and_other_image_types_are_refused()
    {
        Assert.Null(_sanitizer.Clean(Encoding.ASCII.GetBytes("just some text")));
        Assert.Null(_sanitizer.Clean(Concat(Encoding.ASCII.GetBytes("GIF89a"), new byte[100])));
        Assert.Null(_sanitizer.Clean([]));
    }

    [Fact]
    public void A_cut_off_photo_is_refused()
    {
        var photo = RedLeftBlueRight(400, 300, SKEncodedImageFormat.Png);
        var firstHalf = photo[..(photo.Length / 2)];

        Assert.Null(_sanitizer.Clean(firstHalf));
    }

    [Fact]
    public void A_tiny_file_claiming_to_be_a_huge_picture_is_refused_before_decoding()
    {
        // A PNG header that says 100,000 × 100,000 pixels (40 GB once decoded), with no picture after it.
        var pngBomb = PngHeader(100_000, 100_000);

        Assert.Null(_sanitizer.Clean(pngBomb));
    }

    [Fact]
    public void A_phone_photo_marked_turn_right_is_turned_upright_and_loses_its_metadata()
    {
        // The stored picture is 40 × 20: red on the left, blue on the right. EXIF orientation 6 says "turn 90° to the
        // right", so the upright picture is 20 × 40 with red on top.
        var photo = WithExifOrientation(RedLeftBlueRight(40, 20, SKEncodedImageFormat.Jpeg), 6);

        var cleanImage = _sanitizer.Clean(photo);

        Assert.NotNull(cleanImage);
        using var decoded = SKBitmap.Decode(cleanImage.Content);
        Assert.Equal(20, decoded.Width);
        Assert.Equal(40, decoded.Height);
        Assert.True(IsRed(decoded.GetPixel(10, 5)), "top should be red");
        Assert.True(IsBlue(decoded.GetPixel(10, 35)), "bottom should be blue");
        Assert.DoesNotContain("Exif", Encoding.ASCII.GetString(cleanImage.Content));
    }

    // ---------- Helpers ----------

    private static byte[] RedLeftBlueRight(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            using var red = new SKPaint { Color = SKColors.Red };
            using var blue = new SKPaint { Color = SKColors.Blue };
            canvas.DrawRect(0, 0, width / 2f, height, red);
            canvas.DrawRect(width / 2f, 0, width / 2f, height, blue);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 95);
        return data.ToArray();
    }

    private static bool IsRed(SKColor color)
    {
        return color.Red > 200 && color.Blue < 80;
    }

    private static bool IsBlue(SKColor color)
    {
        return color.Blue > 200 && color.Red < 80;
    }

    // Puts an EXIF block (APP1) with one tag, Orientation, right after the JPEG's first two bytes.
    private static byte[] WithExifOrientation(byte[] jpeg, ushort orientation)
    {
        byte[] exif =
        [
            .. "Exif\0\0"u8,
            .. "MM"u8, 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08,      // TIFF header, big-endian, first list at offset 8
            0x00, 0x01,                                        // one tag
            0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01,    // Orientation, type SHORT, 1 value
            (byte)(orientation >> 8), (byte)orientation, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,                            // no next list
        ];
        var length = exif.Length + 2;
        byte[] app1 = [0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. exif];

        return Concat(jpeg[..2], app1, jpeg[2..]);
    }

    private static byte[] PngHeader(int width, int height)
    {
        byte[] ihdrData =
        [
            .. "IHDR"u8,
            (byte)(width >> 24), (byte)(width >> 16), (byte)(width >> 8), (byte)width,
            (byte)(height >> 24), (byte)(height >> 16), (byte)(height >> 8), (byte)height,
            8, 2, 0, 0, 0, // 8 bits, RGB, standard compression, filter and no interlace
        ];
        var crc = Crc32(ihdrData);

        return
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D,
            .. ihdrData,
            (byte)(crc >> 24), (byte)(crc >> 16), (byte)(crc >> 8), (byte)crc,
        ];
    }

    // The checksum PNG chunks carry (the PNG reader refuses a header without the right one).
    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in bytes)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return crc ^ 0xFFFFFFFFu;
    }

    private static byte[] Concat(params byte[][] parts)
    {
        return parts.SelectMany(part => part).ToArray();
    }
}
