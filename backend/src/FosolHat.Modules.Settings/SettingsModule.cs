using FosolHat.Contracts.Settings;
using FosolHat.Modules.Settings.Data;
using FosolHat.Modules.Settings.Repositories;
using FosolHat.Modules.Settings.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FosolHat.Modules.Settings;

public static class SettingsModule
{
    public static IServiceCollection AddSettingsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<SettingsDbContext>(options => options
            .UseNpgsql(
                configuration.GetConnectionString("Database"),
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", SettingsDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        // The unit of work must be the SAME DbContext instance the repositories use in this request,
        // otherwise SaveChangesAsync would save a different (empty) context.
        services.AddScoped<ISettingsUnitOfWork>(provider => provider.GetRequiredService<SettingsDbContext>());
        services.AddScoped<IAppSettingRepository, AppSettingRepository>();

        services.AddMemoryCache();
        services.AddScoped<IAppSettings, AppSettingsReader>();   // used by the other modules
        services.AddScoped<ISettingsAdminService, SettingsAdminService>();

        return services;
    }
}
