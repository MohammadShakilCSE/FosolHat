namespace FosolHat.Application.Common;

/// <summary>Which photos we accept (product photos, complaint photos): JPEG, PNG or WebP, at most 5 MB.</summary>
public static class ImageFormat
{
    public const int MaxSizeInBytes = 5 * 1024 * 1024;

    /// <summary>
    /// Looks at the first bytes of the file (its "signature") and returns ".jpg", ".png" or ".webp",
    /// or null when it is not one of those image types.
    /// </summary>
    /// <remarks>
    /// We don't trust the file name or the content type the browser sends: anyone can rename a file to "photo.jpg".
    /// The first bytes tell what the file really is, and the stored file gets the matching extension.
    /// </remarks>
    public static string? DetectExtension(byte[] content)
    {
        // JPEG starts with FF D8 FF.
        if (StartsWith(content, 0, [0xFF, 0xD8, 0xFF]))
        {
            return ".jpg";
        }

        // PNG starts with 89 'P' 'N' 'G' 0D 0A 1A 0A.
        if (StartsWith(content, 0, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return ".png";
        }

        // WebP starts with "RIFF", four bytes of size, then "WEBP".
        if (StartsWith(content, 0, "RIFF"u8.ToArray()) && StartsWith(content, 8, "WEBP"u8.ToArray()))
        {
            return ".webp";
        }

        return null;
    }

    private static bool StartsWith(byte[] content, int offset, byte[] expected)
    {
        if (content.Length < offset + expected.Length)
        {
            return false;
        }

        for (var i = 0; i < expected.Length; i++)
        {
            if (content[offset + i] != expected[i])
            {
                return false;
            }
        }

        return true;
    }
}
