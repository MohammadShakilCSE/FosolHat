using FosolHat.Modules.Settings.Entities;
using FosolHat.Modules.Settings.Repositories;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Modules.Settings.Data;

public class AppSettingRepository : IAppSettingRepository
{
    private readonly SettingsDbContext _db;

    public AppSettingRepository(SettingsDbContext db)
    {
        _db = db;
    }

    public async Task<List<AppSetting>> ListAsync(CancellationToken cancellationToken)
    {
        return await _db.AppSettings.AsNoTracking().ToListAsync(cancellationToken);
    }

    public async Task<AppSetting?> GetByKeyAsync(string key, CancellationToken cancellationToken)
    {
        return await _db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
    }

    public void Add(AppSetting appSetting)
    {
        _db.AppSettings.Add(appSetting);
    }

    public void Remove(AppSetting appSetting)
    {
        _db.AppSettings.Remove(appSetting);
    }
}
