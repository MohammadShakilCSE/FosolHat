using FosolHat.Application.Support.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Support;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Support;

// The DbContext is also the unit of work: DbContext.SaveChangesAsync implements ISupportUnitOfWork.
public class SupportDbContext : DbContext, ISupportUnitOfWork
{
    public const string Schema = "support";

    public SupportDbContext(DbContextOptions<SupportDbContext> options) : base(options)
    {
    }

    public DbSet<Complaint> Complaints => Set<Complaint>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Infrastructure holds the table configurations of every business area. Take only the ones in this folder,
        // so this context does not create other areas' tables in its schema.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(SupportDbContext).Assembly,
            type => type.Namespace == typeof(SupportDbContext).Namespace);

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
