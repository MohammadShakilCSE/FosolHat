namespace FosolHat.Infrastructure.Catalog;

/// <summary>Where product photos are saved and how browsers reach them. Section "ProductImages" in appsettings.</summary>
public class ProductImageSettings
{
    public const string SectionName = "ProductImages";

    /// <summary>The folder the photos are saved in; a relative path starts at the API's folder. Default: "uploads/products".</summary>
    public string Folder { get; set; } = "uploads/products";

    /// <summary>The URL path the API serves the folder at. Default: "/uploads/products".</summary>
    public string RequestPath { get; set; } = "/uploads/products";

    /// <summary>
    /// The address of the API as browsers see it, e.g. "http://localhost:5080" or "https://api.fosolhat.com".
    /// Photo URLs are this + RequestPath + file name. Required.
    /// </summary>
    public string PublicBaseUrl { get; set; } = string.Empty;

    /// <summary>The folder as a full path.</summary>
    public string GetFullFolderPath(string contentRootPath)
    {
        return Path.GetFullPath(Folder, contentRootPath);
    }
}
