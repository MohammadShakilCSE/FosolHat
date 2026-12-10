using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Fulfillment;

// The DbContext is also the unit of work: DbContext.SaveChangesAsync implements IFulfillmentUnitOfWork.
public class FulfillmentDbContext : DbContext, IFulfillmentUnitOfWork
{
    public const string Schema = "fulfillment";

    public FulfillmentDbContext(DbContextOptions<FulfillmentDbContext> options) : base(options)
    {
    }

    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<Shipment> Shipments => Set<Shipment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Infrastructure holds the table configurations of every business area. Take only the ones in this folder,
        // so this context does not create other areas' tables in its schema.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(FulfillmentDbContext).Assembly,
            type => type.Namespace == typeof(FulfillmentDbContext).Namespace);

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
