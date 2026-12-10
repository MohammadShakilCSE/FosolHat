using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Ordering;

// The DbContext is also the unit of work: DbContext.SaveChangesAsync implements IOrderingUnitOfWork.
public class OrderingDbContext : DbContext, IOrderingUnitOfWork
{
    public const string Schema = "ordering";

    public OrderingDbContext(DbContextOptions<OrderingDbContext> options) : base(options)
    {
    }

    public DbSet<Order> Orders => Set<Order>();
    public DbSet<StandingOrder> StandingOrders => Set<StandingOrder>();
    public DbSet<FarmBox> FarmBoxes => Set<FarmBox>();
    public DbSet<FarmBoxWeek> FarmBoxWeeks => Set<FarmBoxWeek>();
    public DbSet<FarmBoxSubscription> FarmBoxSubscriptions => Set<FarmBoxSubscription>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Infrastructure holds the table configurations of every business area. Take only the ones in this folder,
        // so this context does not create other areas' tables in its schema.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(OrderingDbContext).Assembly,
            type => type.Namespace == typeof(OrderingDbContext).Namespace);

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
