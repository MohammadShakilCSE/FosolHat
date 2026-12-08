using FosolHat.Domain.Settings;
using FosolHat.Application.Settings.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Settings;

// The DbContext is also the unit of work: DbContext.SaveChangesAsync implements ISettingsUnitOfWork.
public class SettingsDbContext : DbContext, ISettingsUnitOfWork
{
    public const string Schema = "settings";

    public SettingsDbContext(DbContextOptions<SettingsDbContext> options) : base(options)
    {
    }

    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Infrastructure holds the table configurations of every business area. Take only the ones in this folder,
        // so this context does not create other areas' tables in its schema.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(SettingsDbContext).Assembly,
            type => type.Namespace == typeof(SettingsDbContext).Namespace);

        // Our ids are created in C# (Guid v7), not by the database.
        // Without this, EF Core may think a new child row already exists and try to UPDATE it.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (entityType.ClrType.IsAssignableTo(typeof(Entity)))
            {
                modelBuilder.Entity(entityType.ClrType).Property(nameof(Entity.Id)).ValueGeneratedNever();
            }
        }
    }
}
