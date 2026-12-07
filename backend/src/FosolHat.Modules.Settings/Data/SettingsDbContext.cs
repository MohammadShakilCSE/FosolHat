using FosolHat.Modules.Settings.Entities;
using FosolHat.Modules.Settings.Repositories;
using FosolHat.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Modules.Settings.Data;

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
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SettingsDbContext).Assembly);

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
