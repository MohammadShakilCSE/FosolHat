namespace FosolHat.Infrastructure.Supply;

/// <summary>Where photos of weighed produce are saved. Section "HarvestPhotos" in appsettings.</summary>
public class HarvestPhotoSettings
{
    public const string SectionName = "HarvestPhotos";

    /// <summary>
    /// The folder the photos are saved in; a relative path starts at the API's folder. Default: "private-uploads/harvests".
    /// It must NOT be a folder the API serves as public files: only the hub's agents and ops may see these photos.
    /// </summary>
    public string Folder { get; set; } = "private-uploads/harvests";

    /// <summary>The folder as a full path.</summary>
    public string GetFullFolderPath(string contentRootPath)
    {
        return Path.GetFullPath(Folder, contentRootPath);
    }
}
