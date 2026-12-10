namespace FosolHat.Infrastructure.Fulfillment;

/// <summary>Where proof-of-delivery photos are saved. Section "DeliveryPhotos" in appsettings.</summary>
public class DeliveryPhotoSettings
{
    public const string SectionName = "DeliveryPhotos";

    /// <summary>
    /// The folder the photos are saved in; a relative path starts at the API's folder. Default: "private-uploads/deliveries".
    /// It must NOT be a folder the API serves as public files: these photos show buyers' doors.
    /// </summary>
    public string Folder { get; set; } = "private-uploads/deliveries";

    /// <summary>The folder as a full path.</summary>
    public string GetFullFolderPath(string contentRootPath)
    {
        return Path.GetFullPath(Folder, contentRootPath);
    }
}
