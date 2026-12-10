using FosolHat.Application.Support.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace FosolHat.Infrastructure.Support;

/// <summary>
/// Keeps complaint photos as files in a private folder on the API server. Good for development and a single server.
/// With several servers, replace it with private object storage (S3, R2, ...).
/// </summary>
public class LocalComplaintPhotoStorage : IComplaintPhotoStorage
{
    private readonly string _folder;

    public LocalComplaintPhotoStorage(IOptions<ComplaintPhotoSettings> settings, IHostEnvironment environment)
    {
        _folder = settings.Value.GetFullFolderPath(environment.ContentRootPath);
    }

    public async Task<string> SaveAsync(Guid complaintId, byte[] content, string extension, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_folder);

        var fileName = $"{complaintId:N}{extension}";
        await File.WriteAllBytesAsync(Path.Combine(_folder, fileName), content, cancellationToken);
        return fileName;
    }

    public async Task<byte[]?> ReadAsync(string fileName, CancellationToken cancellationToken)
    {
        // GetFileName drops any folder part, so a file name from the database can never point outside the folder.
        var path = Path.Combine(_folder, Path.GetFileName(fileName));
        if (!File.Exists(path))
        {
            return null;
        }

        return await File.ReadAllBytesAsync(path, cancellationToken);
    }
}
