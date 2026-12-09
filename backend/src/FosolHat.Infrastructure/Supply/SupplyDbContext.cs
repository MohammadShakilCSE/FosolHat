using FosolHat.Application.Supply.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Supply;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Supply;

// The DbContext is also the unit of work: DbContext.SaveChangesAsync implements ISupplyUnitOfWork.
public class SupplyDbContext : DbContext, ISupplyUnitOfWork
{
    public const string Schema = "supply";

    public SupplyDbContext(DbContextOptions<SupplyDbContext> options) : base(options)
    {
    }

    public DbSet<Hub> Hubs => Set<Hub>();
    public DbSet<Farmer> Farmers => Set<Farmer>();
    public DbSet<Allocation> Allocations => Set<Allocation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Infrastructure holds the table configurations of every business area. Take only the ones in this folder,
        // so this context does not create other areas' tables in its schema.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(SupplyDbContext).Assembly,
            type => type.Namespace == typeof(SupplyDbContext).Namespace);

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
