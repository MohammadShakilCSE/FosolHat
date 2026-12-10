using FosolHat.Application.Supply.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace FosolHat.Infrastructure.Supply;

/// <summary>
/// Keeps hub agents' photos of weighed produce as files in a private folder on the API server. Good for development and a single
/// server. With several servers, replace it with private object storage (S3, R2, ...).
/// </summary>
public class LocalHarvestPhotoStorage : IHarvestPhotoStorage
{
    private readonly string _folder;

    public LocalHarvestPhotoStorage(IOptions<HarvestPhotoSettings> settings, IHostEnvironment environment)
    {
        _folder = settings.Value.GetFullFolderPath(environment.ContentRootPath);
    }

    public async Task<string> SaveAsync(Guid harvestLogId, byte[] content, string extension, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_folder);

        var fileName = $"{harvestLogId:N}{extension}";
        await File.WriteAllBytesAsync(Path.Combine(_folder, fileName), content, cancellationToken);
        return fileName;
    }

    public async Task<byte[]?> ReadAsync(string fileName, CancellationToken cancellationToken)
    {
        var path = GetPath(fileName);
        if (!File.Exists(path))
        {
            return null;
        }

        return await File.ReadAllBytesAsync(path, cancellationToken);
    }

    public Task DeleteAsync(string fileName, CancellationToken cancellationToken)
    {
        var path = GetPath(fileName);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string GetPath(string fileName)
    {
        // GetFileName drops any folder part, so a file name from the database can never point outside the folder.
        return Path.Combine(_folder, Path.GetFileName(fileName));
    }
}
