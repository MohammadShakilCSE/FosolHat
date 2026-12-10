using FosolHat.Application.Notifications.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Notifications;

// The DbContext is also the unit of work: DbContext.SaveChangesAsync implements INotificationsUnitOfWork.
public class NotificationsDbContext : DbContext, INotificationsUnitOfWork
{
    public const string Schema = "notifications";

    public NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : base(options)
    {
    }

    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Infrastructure holds the table configurations of every business area. Take only the ones in this folder,
        // so this context does not create other areas' tables in its schema.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(NotificationsDbContext).Assembly,
            type => type.Namespace == typeof(NotificationsDbContext).Namespace);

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
