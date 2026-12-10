using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Money;

// The DbContext is also the unit of work: DbContext.SaveChangesAsync implements IMoneyUnitOfWork.
public class MoneyDbContext : DbContext, IMoneyUnitOfWork
{
    public const string Schema = "money";

    public MoneyDbContext(DbContextOptions<MoneyDbContext> options) : base(options)
    {
    }

    public DbSet<Journal> Journals => Set<Journal>();
    public DbSet<PayoutBatch> PayoutBatches => Set<PayoutBatch>();
    public DbSet<OnlineTopUp> OnlineTopUps => Set<OnlineTopUp>();
    public DbSet<CreditTerms> CreditTerms => Set<CreditTerms>();
    public DbSet<Invoice> Invoices => Set<Invoice>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Infrastructure holds the table configurations of every business area. Take only the ones in this folder,
        // so this context does not create other areas' tables in its schema.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(MoneyDbContext).Assembly,
            type => type.Namespace == typeof(MoneyDbContext).Namespace);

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
