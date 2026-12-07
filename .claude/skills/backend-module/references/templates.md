# Reference code

A complete, working example: the `Order` entity in the `Ordering` module, with the "change a line" and "skip this week" features. It compiled, its tests passed, and it was tried against the running API. Copy the shape and rename `Ordering`/`Order`/`orders` for your module. The business rules here are examples; take the real ones from `docs/architecture.md`.

Already in the repo and used below:
- `FosolHat.SharedKernel.Entity`: base class that gives every entity a `Guid Id`.
- `NotFoundException` (404), `BusinessRuleException` (409), `ForbiddenException` (403) in `FosolHat.SharedKernel`. `AppExceptionHandler` in the API turns them into JSON error responses.

## Contents
1. Module project file
2. Entity with business rules
3. Child entity
4. DTOs
5. Service
6. DbContext
7. Table configuration
8. Controller
9. Module registration
10. Entity tests

## 1. Module project file

Add the two EF packages the first time a module needs a database. Use the 10.x versions (11.x needs .NET 11).

`backend/src/FosolHat.Modules.Ordering/FosolHat.Modules.Ordering.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\FosolHat.SharedKernel\FosolHat.SharedKernel.csproj" />
    <ProjectReference Include="..\FosolHat.Contracts\FosolHat.Contracts.csproj" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="EFCore.NamingConventions" Version="10.0.1" />
    <PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.4" />
  </ItemGroup>
</Project>
```

## 2. Entity with business rules

Properties have private setters. The only way to change an order is to call a method, and each method checks the rules first and throws BusinessRuleException if a rule is broken. Pass `now` in as a parameter so tests can control time.

`backend/src/FosolHat.Modules.Ordering/Entities/Order.cs`

```csharp
using FosolHat.SharedKernel;

namespace FosolHat.Modules.Ordering.Entities;

public class Order : Entity
{
    private readonly List<OrderLine> _lines = new();

    // Needed by EF Core to load orders from the database.
    private Order()
    {
    }

    public Order(Guid cycleId, Guid organizationId, DateTimeOffset cutoffAt)
    {
        CycleId = cycleId;
        OrganizationId = organizationId;
        CutoffAt = cutoffAt;
        Status = OrderStatus.Draft;
    }

    public Guid CycleId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public DateTimeOffset CutoffAt { get; private set; }
    public OrderStatus Status { get; private set; }
    public IReadOnlyList<OrderLine> Lines => _lines;

    public void SetLine(Guid productId, decimal quantity, DateTimeOffset now)
    {
        EnsureCanBeChanged(now);

        if (quantity < 0)
        {
            throw new BusinessRuleException("order.negative_quantity", "Quantity cannot be negative.");
        }

        var existingLine = _lines.Find(line => line.ProductId == productId);

        if (quantity == 0)
        {
            if (existingLine != null)
            {
                _lines.Remove(existingLine);
            }

            return;
        }

        if (existingLine == null)
        {
            _lines.Add(new OrderLine(productId, quantity));
        }
        else
        {
            existingLine.ChangeQuantity(quantity);
        }
    }

    public void Skip(DateTimeOffset now)
    {
        EnsureCanBeChanged(now);
        Status = OrderStatus.Skipped;
    }

    private void EnsureCanBeChanged(DateTimeOffset now)
    {
        if (Status != OrderStatus.Draft)
        {
            throw new BusinessRuleException("order.not_draft", "Only draft orders can be changed.");
        }

        if (now >= CutoffAt)
        {
            throw new BusinessRuleException("order.cutoff_passed", "The cut-off time for this order has passed.");
        }
    }
}
```

## 3. Child entity

The constructor and setters are internal, so only Order can create or change its lines.

`backend/src/FosolHat.Modules.Ordering/Entities/OrderLine.cs`

```csharp
using FosolHat.SharedKernel;

namespace FosolHat.Modules.Ordering.Entities;

public class OrderLine : Entity
{
    // Needed by EF Core to load lines from the database.
    private OrderLine()
    {
    }

    // Internal: only Order creates and changes its lines.
    internal OrderLine(Guid productId, decimal quantity)
    {
        ProductId = productId;
        Quantity = quantity;
    }

    public Guid ProductId { get; private set; }
    public decimal Quantity { get; private set; }

    internal void ChangeQuantity(decimal quantity)
    {
        Quantity = quantity;
    }
}
```

`backend/src/FosolHat.Modules.Ordering/Entities/OrderStatus.cs`

```csharp
namespace FosolHat.Modules.Ordering.Entities;

public enum OrderStatus
{
    Draft,
    Skipped,
    Cancelled,
    Locked,
}
```

## 4. DTOs

What the API sends and receives. Never return an entity from a controller. Enums are sent as strings. Validation attributes go on the record parameters, without `[property: ...]`.

`backend/src/FosolHat.Modules.Ordering/Dtos/OrderDto.cs`

```csharp
using FosolHat.Modules.Ordering.Entities;

namespace FosolHat.Modules.Ordering.Dtos;

public record OrderDto(
    Guid Id,
    Guid CycleId,
    string Status,
    DateTimeOffset CutoffAt,
    List<OrderLineDto> Lines)
{
    public static OrderDto From(Order order)
    {
        var lines = order.Lines
            .Select(line => new OrderLineDto(line.ProductId, line.Quantity))
            .ToList();

        return new OrderDto(order.Id, order.CycleId, order.Status.ToString(), order.CutoffAt, lines);
    }
}

public record OrderLineDto(Guid ProductId, decimal Quantity);
```

`backend/src/FosolHat.Modules.Ordering/Dtos/SetOrderLineRequest.cs`

```csharp
using System.ComponentModel.DataAnnotations;

namespace FosolHat.Modules.Ordering.Dtos;

public record SetOrderLineRequest(
    Guid ProductId,
    [Range(typeof(decimal), "0", "10000")] decimal Quantity);
```

## 5. Service

One service per main entity. Each method: load from the database, call the entity method, save, return a DTO. Read-only queries use AsNoTracking(). Get the current time from TimeProvider.

`backend/src/FosolHat.Modules.Ordering/Services/OrderService.cs`

```csharp
using FosolHat.Modules.Ordering.Data;
using FosolHat.Modules.Ordering.Dtos;
using FosolHat.Modules.Ordering.Entities;
using FosolHat.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Modules.Ordering.Services;

public class OrderService
{
    private readonly OrderingDbContext _db;
    private readonly TimeProvider _timeProvider;

    public OrderService(OrderingDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<OrderDto> GetAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order == null)
        {
            throw new NotFoundException("order.not_found", $"Order {orderId} was not found.");
        }

        return OrderDto.From(order);
    }

    public async Task<OrderDto> SetLineAsync(Guid orderId, SetOrderLineRequest request, CancellationToken cancellationToken)
    {
        var order = await LoadOrderAsync(orderId, cancellationToken);

        order.SetLine(request.ProductId, request.Quantity, _timeProvider.GetUtcNow());

        await _db.SaveChangesAsync(cancellationToken);
        return OrderDto.From(order);
    }

    public async Task SkipAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await LoadOrderAsync(orderId, cancellationToken);

        order.Skip(_timeProvider.GetUtcNow());

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Order> LoadOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await _db.Orders
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order == null)
        {
            throw new NotFoundException("order.not_found", $"Order {orderId} was not found.");
        }

        return order;
    }
}
```

## 6. DbContext

One per module, with its own schema. Keep the ValueGeneratedNever loop in every DbContext.

`backend/src/FosolHat.Modules.Ordering/Data/OrderingDbContext.cs`

```csharp
using FosolHat.Modules.Ordering.Entities;
using FosolHat.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Modules.Ordering.Data;

public class OrderingDbContext : DbContext
{
    public const string Schema = "ordering";

    public OrderingDbContext(DbContextOptions<OrderingDbContext> options) : base(options)
    {
    }

    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrderingDbContext).Assembly);

        // Our ids are created in C# (Guid v7), not by the database.
        // Without this, EF Core thinks a new OrderLine already exists and tries to UPDATE it.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (entityType.ClrType.IsAssignableTo(typeof(Entity)))
            {
                modelBuilder.Entity(entityType.ClrType).Property(nameof(Entity.Id)).ValueGeneratedNever();
            }
        }
    }
}
```

## 7. Table configuration

One file per entity. Explicit plural snake_case table names, required foreign keys, explicit decimal precision, enums stored as strings.

`backend/src/FosolHat.Modules.Ordering/Data/OrderConfiguration.cs`

```csharp
using FosolHat.Modules.Ordering.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Modules.Ordering.Data;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(o => new { o.CycleId, o.OrganizationId });

        builder.HasMany(o => o.Lines)
            .WithOne()
            .HasForeignKey("OrderId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
    }
}
```

`backend/src/FosolHat.Modules.Ordering/Data/OrderLineConfiguration.cs`

```csharp
using FosolHat.Modules.Ordering.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Modules.Ordering.Data;

public class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> builder)
    {
        builder.ToTable("order_lines");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.Quantity).HasPrecision(12, 3);
    }
}
```

## 8. Controller

Thin: call one service method and return Ok/NoContent. No database code and no business rules. List every status code the action can return, so the generated TypeScript client knows about them.

`backend/src/FosolHat.Modules.Ordering/Controllers/OrdersController.cs`

```csharp
using FosolHat.Modules.Ordering.Dtos;
using FosolHat.Modules.Ordering.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Modules.Ordering.Controllers;

[ApiController]
[Route("orders")]
public class OrdersController : ControllerBase
{
    private readonly OrderService _orderService;

    public OrdersController(OrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpGet("{orderId:guid}")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> Get(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await _orderService.GetAsync(orderId, cancellationToken);
        return Ok(order);
    }

    [HttpPatch("{orderId:guid}/lines")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDto>> SetLine(Guid orderId, SetOrderLineRequest request, CancellationToken cancellationToken)
    {
        var order = await _orderService.SetLineAsync(orderId, request, cancellationToken);
        return Ok(order);
    }

    [HttpPost("{orderId:guid}/skip")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Skip(Guid orderId, CancellationToken cancellationToken)
    {
        await _orderService.SkipAsync(orderId, cancellationToken);
        return NoContent();
    }
}
```

## 9. Module registration

Registers the DbContext and every service of the module.

`backend/src/FosolHat.Modules.Ordering/OrderingModule.cs`

```csharp
using FosolHat.Modules.Ordering.Data;
using FosolHat.Modules.Ordering.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FosolHat.Modules.Ordering;

public static class OrderingModule
{
    public static IServiceCollection AddOrderingModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<OrderingDbContext>(options => options
            .UseNpgsql(
                configuration.GetConnectionString("Database"),
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", OrderingDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<OrderService>();

        return services;
    }
}
```

## 10. Entity tests

Test every rule: the allowed case and the rejected case. These need no database and run in milliseconds.

`backend/tests/FosolHat.Modules.Ordering.Tests/FosolHat.Modules.Ordering.Tests.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\FosolHat.Modules.Ordering\FosolHat.Modules.Ordering.csproj" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />
    <PackageReference Include="xunit.runner.visualstudio" Version="4.0.2">
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
      <PrivateAssets>all</PrivateAssets>
    </PackageReference>
    <PackageReference Include="xunit.v3" Version="4.0.4" />
  </ItemGroup>
</Project>
```

`backend/tests/FosolHat.Modules.Ordering.Tests/OrderTests.cs`

```csharp
using FosolHat.Modules.Ordering.Entities;
using FosolHat.SharedKernel;
using Xunit;

namespace FosolHat.Modules.Ordering.Tests;

public class OrderTests
{
    // Tuesday 22:00 Dhaka time.
    private static readonly DateTimeOffset Cutoff = new(2026, 12, 8, 22, 0, 0, TimeSpan.FromHours(6));
    private static readonly DateTimeOffset BeforeCutoff = Cutoff.AddHours(-1);
    private static readonly DateTimeOffset AfterCutoff = Cutoff.AddMinutes(1);

    private static Order CreateDraftOrder()
    {
        return new Order(cycleId: Guid.NewGuid(), organizationId: Guid.NewGuid(), cutoffAt: Cutoff);
    }

    [Fact]
    public void Skip_before_cutoff_marks_order_as_skipped()
    {
        var order = CreateDraftOrder();

        order.Skip(BeforeCutoff);

        Assert.Equal(OrderStatus.Skipped, order.Status);
    }

    [Fact]
    public void Skip_after_cutoff_is_not_allowed()
    {
        var order = CreateDraftOrder();

        var error = Assert.Throws<BusinessRuleException>(() => order.Skip(AfterCutoff));

        Assert.Equal("order.cutoff_passed", error.Code);
        Assert.Equal(OrderStatus.Draft, order.Status);
    }

    [Fact]
    public void SetLine_with_zero_quantity_removes_the_line()
    {
        var order = CreateDraftOrder();
        var productId = Guid.NewGuid();
        order.SetLine(productId, 5, BeforeCutoff);

        order.SetLine(productId, 0, BeforeCutoff);

        Assert.Empty(order.Lines);
    }

    [Fact]
    public void SetLine_with_negative_quantity_is_not_allowed()
    {
        var order = CreateDraftOrder();

        var error = Assert.Throws<BusinessRuleException>(() => order.SetLine(Guid.NewGuid(), -1, BeforeCutoff));

        Assert.Equal("order.negative_quantity", error.Code);
    }
}
```

