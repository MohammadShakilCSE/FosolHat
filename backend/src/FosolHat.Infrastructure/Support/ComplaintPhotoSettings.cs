namespace FosolHat.Infrastructure.Support;

/// <summary>Where complaint photos are saved. Section "ComplaintPhotos" in appsettings.</summary>
public class ComplaintPhotoSettings
{
    public const string SectionName = "ComplaintPhotos";

    /// <summary>
    /// The folder the photos are saved in; a relative path starts at the API's folder. Default: "private-uploads/complaints".
    /// It must NOT be a folder the API serves as public files: these photos are only for the buyer and ops.
    /// </summary>
    public string Folder { get; set; } = "private-uploads/complaints";

    /// <summary>The folder as a full path.</summary>
    public string GetFullFolderPath(string contentRootPath)
    {
        return Path.GetFullPath(Folder, contentRootPath);
    }
}
