using FosolHat.Domain.Cycles;
using FosolHat.Application.Cycles.Interfaces;
using FosolHat.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Cycles;

// The DbContext is also the unit of work: DbContext.SaveChangesAsync implements ICyclesUnitOfWork.
public class CyclesDbContext : DbContext, ICyclesUnitOfWork
{
    public const string Schema = "cycles";

    public CyclesDbContext(DbContextOptions<CyclesDbContext> options) : base(options)
    {
    }

    public DbSet<CycleSchedule> CycleSchedules => Set<CycleSchedule>();
    public DbSet<Cycle> Cycles => Set<Cycle>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Infrastructure holds the table configurations of every business area. Take only the ones in this folder,
        // so this context does not create other areas' tables in its schema.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(CyclesDbContext).Assembly,
            type => type.Namespace == typeof(CyclesDbContext).Namespace);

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
