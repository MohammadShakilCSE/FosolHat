using FosolHat.Modules.Catalog.Entities;
using FosolHat.Modules.Catalog.Repositories;
using FosolHat.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Modules.Catalog.Data;

// The DbContext is also the unit of work: DbContext.SaveChangesAsync implements ICatalogUnitOfWork.
public class CatalogDbContext : DbContext, ICatalogUnitOfWork
{
    public const string Schema = "catalog";

    public CatalogDbContext(DbContextOptions<CatalogDbContext> options) : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogDbContext).Assembly);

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
