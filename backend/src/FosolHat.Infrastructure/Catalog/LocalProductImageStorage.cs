using FosolHat.Application.Catalog.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace FosolHat.Infrastructure.Catalog;

/// <summary>
/// Keeps product photos as files in a folder on the API server; Program.cs serves that folder.
/// Good for development and a single server. With several servers, replace it with object storage (S3, R2, ...).
/// </summary>
public class LocalProductImageStorage : IProductImageStorage
{
    private readonly ProductImageSettings _settings;
    private readonly string _folder;

    public LocalProductImageStorage(IOptions<ProductImageSettings> settings, IHostEnvironment environment)
    {
        _settings = settings.Value;
        _folder = _settings.GetFullFolderPath(environment.ContentRootPath);
    }

    public async Task<string> SaveAsync(Guid productId, byte[] content, string extension, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_folder);

        // The random part makes every upload a new file name (see the interface).
        var randomPart = Guid.NewGuid().ToString("N")[..8];
        var fileName = $"{productId:N}-{randomPart}{extension}";

        await File.WriteAllBytesAsync(Path.Combine(_folder, fileName), content, cancellationToken);
        return fileName;
    }

    public Task DeleteAsync(string fileName, CancellationToken cancellationToken)
    {
        // GetFileName drops any folder part, so a file name from the database can never point outside the folder.
        var path = Path.Combine(_folder, Path.GetFileName(fileName));
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public string GetUrl(string fileName)
    {
        return $"{_settings.PublicBaseUrl.TrimEnd('/')}{_settings.RequestPath}/{fileName}";
    }
}
