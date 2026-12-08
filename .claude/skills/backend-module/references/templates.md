# Reference code

Sections 1-11 are the real Catalog code (products and categories), tested against PostgreSQL through the running API. Section 12 is an `Order` example showing what Catalog does not need: an entity with real business rules, child rows, and tests for those rules. Copy the shape and rename for your business area.

Already in the repo and used below:
- `FosolHat.Domain.Common.Entity`: base class that gives every entity a `Guid Id`. `BusinessRuleException` (409) is next to it, in `FosolHat.Domain.Common`.
- `NotFoundException` (404), `ForbiddenException` (403), `UnauthorizedException` (401), `TooManyRequestsException` (429), `BadRequestException` (400) in `FosolHat.Application.Common`. `AppExceptionHandler` in the API turns all of them into JSON error responses.
- `Roles` (for `[Authorize(Roles = ...)]`) and `ICurrentUser` (the caller's user id, for ownership checks in services) in `FosolHat.Application.Common`. Login itself is in the Identity folders.

## Contents
1. Where each file goes
2. Entities
3. DTOs
4. Repository interfaces and unit of work
5. Service interface and service
6. DbContext (also the unit of work)
7. Repository implementations
8. Table configuration
9. Controller
10. Registration
11. Tests: entities and services
12. Entity with business rules and child rows (Order example)

## 1. Where each file goes

There are no per-module projects. A business area is a folder in each of the four layers:

| What | Folder | Namespace |
|---|---|---|
| Entities, enums | `src/FosolHat.Domain/<Area>/` | `FosolHat.Domain.<Area>` |
| DTOs | `src/FosolHat.Application/<Area>/Dtos/` | `FosolHat.Application.<Area>.Dtos` |
| Repository, unit-of-work and outside-service interfaces | `src/FosolHat.Application/<Area>/Interfaces/` | `FosolHat.Application.<Area>.Interfaces` |
| Service interfaces and services | `src/FosolHat.Application/<Area>/Services/` | `FosolHat.Application.<Area>.Services` |
| DbContext, repositories, configurations, migrations | `src/FosolHat.Infrastructure/<Area>/` | `FosolHat.Infrastructure.<Area>` |
| Controllers | `src/FosolHat.Api/Controllers/<Area>/` | `FosolHat.Api.Controllers.<Area>` |
| Entity tests | `tests/FosolHat.Domain.Tests/<Area>/` | `FosolHat.Domain.Tests.<Area>` |
| Service tests | `tests/FosolHat.Application.Tests/<Area>/` | `FosolHat.Application.Tests.<Area>` |

The project files already have every package needed (EF Core and Npgsql in Infrastructure only), so a new business area needs no `.csproj` changes.
## 2. Entities

Private setters; change data only through methods. Private parameterless constructor for EF Core. Products are deactivated, never deleted.

`backend/src/FosolHat.Domain/Catalog/Product.cs`

```csharp
using FosolHat.Domain.Common;

namespace FosolHat.Domain.Catalog;

/// <summary>
/// Something Fosol Hat can sell (e.g. Tomato, sold per Kg). This is the master record only:
/// the price changes every week and will live in a price list per cycle, not here.
/// </summary>
public class Product : Entity
{
    // Needed by EF Core to load products from the database.
    private Product()
    {
        NameBn = string.Empty;
        NameEn = string.Empty;
    }

    public Product(string nameBn, string nameEn, Guid categoryId, ProductUnit unit)
    {
        NameBn = nameBn.Trim();
        NameEn = nameEn.Trim();
        CategoryId = categoryId;
        Unit = unit;
        IsActive = true;
    }

    public string NameBn { get; private set; }
    public string NameEn { get; private set; }
    public Guid CategoryId { get; private set; }
    public ProductUnit Unit { get; private set; }

    // Products are never deleted, because old orders still point to them. Inactive products are hidden from buyers.
    public bool IsActive { get; private set; }

    public void Update(string nameBn, string nameEn, Guid categoryId, ProductUnit unit)
    {
        NameBn = nameBn.Trim();
        NameEn = nameEn.Trim();
        CategoryId = categoryId;
        Unit = unit;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
    }
}
```

`backend/src/FosolHat.Domain/Catalog/ProductUnit.cs`

```csharp
namespace FosolHat.Domain.Catalog;

/// <summary>How a product is sold and counted in orders. Stored and sent as text ("Kg").</summary>
public enum ProductUnit
{
    Kg,
    Piece,
    Dozen,
}
```

## 3. DTOs

Response DTO with a static From(entity). One Save...Request for both create and update. Validation attributes on the record parameters, without `[property: ...]`. Enums travel as text ("Kg") thanks to the JsonStringEnumConverter in Program.cs; add [EnumDataType] so numbers like 7 are rejected.

`backend/src/FosolHat.Application/Catalog/Dtos/ProductDtos.cs`

```csharp
using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Catalog;

namespace FosolHat.Application.Catalog.Dtos;

/// <summary>A product as returned by the API.</summary>
/// <param name="Id">Product id.</param>
/// <param name="NameBn">Name in Bangla, e.g. "টমেটো".</param>
/// <param name="NameEn">Name in English, e.g. "Tomato".</param>
/// <param name="CategoryId">The category this product belongs to.</param>
/// <param name="Unit">How it is sold: Kg, Piece or Dozen.</param>
/// <param name="IsActive">False when hidden from buyers.</param>
public record ProductDto(
    Guid Id,
    string NameBn,
    string NameEn,
    Guid CategoryId,
    ProductUnit Unit,
    bool IsActive)
{
    public static ProductDto From(Product product)
    {
        return new ProductDto(
            product.Id,
            product.NameBn,
            product.NameEn,
            product.CategoryId,
            product.Unit,
            product.IsActive);
    }
}

/// <summary>Body for creating or updating a product.</summary>
/// <param name="NameBn">Name in Bangla, 1 to 150 characters.</param>
/// <param name="NameEn">Name in English, 1 to 150 characters.</param>
/// <param name="CategoryId">An existing category.</param>
/// <param name="Unit">Kg, Piece or Dozen.</param>
public record SaveProductRequest(
    [Required, StringLength(150)] string NameBn,
    [Required, StringLength(150)] string NameEn,
    Guid CategoryId,
    // Without this, a number like 7 would be accepted as a unit even though no such unit exists.
    [EnumDataType(typeof(ProductUnit))] ProductUnit Unit);
```

## 4. Repository interfaces and unit of work

Interfaces live in Application/<Area>/Interfaces/. One repository per main entity, with only the methods services actually need; no IQueryable and no generic base. One unit-of-work interface per business area.

`backend/src/FosolHat.Application/Catalog/Interfaces/IProductRepository.cs`

```csharp
using FosolHat.Domain.Catalog;

namespace FosolHat.Application.Catalog.Interfaces;

/// <summary>
/// Loads and adds products. Does not save: call <see cref="ICatalogUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface IProductRepository
{
    /// <summary>Read-only list (changes to these objects are NOT saved), ordered by English name.</summary>
    Task<List<Product>> ListAsync(Guid? categoryId, bool includeInactive, CancellationToken cancellationToken);

    /// <summary>The product, tracked so that changes to it are saved by the unit of work. Null if it does not exist.</summary>
    Task<Product?> GetByIdAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Marks a new product to be inserted on the next save.</summary>
    void Add(Product product);
}
```

`backend/src/FosolHat.Application/Catalog/Interfaces/ICategoryRepository.cs`

```csharp
using FosolHat.Domain.Catalog;

namespace FosolHat.Application.Catalog.Interfaces;

/// <summary>
/// Loads and adds categories. Does not save: call <see cref="ICatalogUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface ICategoryRepository
{
    /// <summary>Read-only list (changes to these objects are NOT saved), ordered by sort order and English name.</summary>
    Task<List<Category>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The category, tracked so that changes to it are saved by the unit of work. Null if it does not exist.</summary>
    Task<Category?> GetByIdAsync(Guid categoryId, CancellationToken cancellationToken);

    /// <summary>True if a category with this id exists. Cheaper than loading it.</summary>
    Task<bool> ExistsAsync(Guid categoryId, CancellationToken cancellationToken);

    /// <summary>
    /// True if another category already uses this English name (case-insensitive, surrounding spaces ignored).
    /// Pass <paramref name="exceptCategoryId"/> when updating, so a category does not clash with itself.
    /// </summary>
    Task<bool> NameExistsAsync(string nameEn, Guid? exceptCategoryId, CancellationToken cancellationToken);

    /// <summary>Marks a new category to be inserted on the next save.</summary>
    void Add(Category category);
}
```

`backend/src/FosolHat.Application/Catalog/Interfaces/ICatalogUnitOfWork.cs`

```csharp
namespace FosolHat.Application.Catalog.Interfaces;

/// <summary>
/// Saves every change made through the Catalog repositories in one database transaction.
/// Services call it once, at the end of a use case. Implemented by <c>CatalogDbContext</c>.
/// </summary>
public interface ICatalogUnitOfWork
{
    /// <summary>Writes all pending inserts and updates. Returns the number of rows written.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
```

## 5. Service interface and service

One service per main entity. Depends only on repository and unit-of-work interfaces, never on the DbContext. Each method: load -> entity method -> SaveChangesAsync -> DTO. Throw NotFoundException for missing records and BusinessRuleException for broken rules.

`backend/src/FosolHat.Application/Catalog/Services/IProductService.cs`

```csharp
using FosolHat.Application.Catalog.Dtos;

namespace FosolHat.Application.Catalog.Services;

/// <summary>
/// Use cases for the product master list. Called by controllers (and later by background jobs).
/// Throws <see cref="FosolHat.Application.Common.NotFoundException"/> when a product or category does not exist.
/// </summary>
public interface IProductService
{
    /// <summary>Products ordered by English name, optionally filtered by category. Inactive products only when asked.</summary>
    Task<List<ProductDto>> GetAllAsync(Guid? categoryId, bool includeInactive, CancellationToken cancellationToken);

    /// <summary>One product, active or not.</summary>
    Task<ProductDto> GetAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Creates an active product in an existing category.</summary>
    Task<ProductDto> CreateAsync(SaveProductRequest request, CancellationToken cancellationToken);

    /// <summary>Changes names, category and unit. The new category must exist.</summary>
    Task<ProductDto> UpdateAsync(Guid productId, SaveProductRequest request, CancellationToken cancellationToken);

    /// <summary>Hides the product from buyers. Safe to call on an already inactive product.</summary>
    Task DeactivateAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Makes the product available again. Safe to call on an already active product.</summary>
    Task ActivateAsync(Guid productId, CancellationToken cancellationToken);
}
```

`backend/src/FosolHat.Application/Catalog/Services/ProductService.cs`

```csharp
using FosolHat.Application.Catalog.Dtos;
using FosolHat.Domain.Catalog;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Catalog.Services;

public class ProductService : IProductService
{
    private readonly IProductRepository _productRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly ICatalogUnitOfWork _unitOfWork;

    public ProductService(
        IProductRepository productRepository,
        ICategoryRepository categoryRepository,
        ICatalogUnitOfWork unitOfWork)
    {
        _productRepository = productRepository;
        _categoryRepository = categoryRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<List<ProductDto>> GetAllAsync(Guid? categoryId, bool includeInactive, CancellationToken cancellationToken)
    {
        var products = await _productRepository.ListAsync(categoryId, includeInactive, cancellationToken);
        return products.Select(ProductDto.From).ToList();
    }

    public async Task<ProductDto> GetAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(productId, cancellationToken);
        return ProductDto.From(product);
    }

    public async Task<ProductDto> CreateAsync(SaveProductRequest request, CancellationToken cancellationToken)
    {
        await EnsureCategoryExistsAsync(request.CategoryId, cancellationToken);

        var product = new Product(request.NameBn, request.NameEn, request.CategoryId, request.Unit);

        _productRepository.Add(product);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductDto.From(product);
    }

    public async Task<ProductDto> UpdateAsync(Guid productId, SaveProductRequest request, CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(productId, cancellationToken);
        await EnsureCategoryExistsAsync(request.CategoryId, cancellationToken);

        product.Update(request.NameBn, request.NameEn, request.CategoryId, request.Unit);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductDto.From(product);
    }

    public async Task DeactivateAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(productId, cancellationToken);

        product.Deactivate();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ActivateAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(productId, cancellationToken);

        product.Activate();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<Product> LoadProductAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await _productRepository.GetByIdAsync(productId, cancellationToken);

        if (product == null)
        {
            throw new NotFoundException("product.not_found", $"Product {productId} was not found.");
        }

        return product;
    }

    private async Task EnsureCategoryExistsAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        var categoryExists = await _categoryRepository.ExistsAsync(categoryId, cancellationToken);

        if (!categoryExists)
        {
            throw new NotFoundException("category.not_found", $"Category {categoryId} was not found.");
        }
    }
}
```

## 6. DbContext (also the unit of work)

One per business area, own schema. It implements the area's unit-of-work interface. Keep the ValueGeneratedNever loop and the namespace filter.

`backend/src/FosolHat.Infrastructure/Catalog/CatalogDbContext.cs`

```csharp
using FosolHat.Domain.Catalog;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Catalog;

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
        // Infrastructure holds the table configurations of every business area. Take only the ones in this folder,
        // so this context does not create other areas' tables in its schema.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(CatalogDbContext).Assembly,
            type => type.Namespace == typeof(CatalogDbContext).Namespace);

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
```

## 7. Repository implementations

EF Core code lives only here. Read lists with AsNoTracking(); GetByIdAsync stays tracked so changes are saved.

`backend/src/FosolHat.Infrastructure/Catalog/ProductRepository.cs`

```csharp
using FosolHat.Domain.Catalog;
using FosolHat.Application.Catalog.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Catalog;

public class ProductRepository : IProductRepository
{
    private readonly CatalogDbContext _db;

    public ProductRepository(CatalogDbContext db)
    {
        _db = db;
    }

    public async Task<List<Product>> ListAsync(Guid? categoryId, bool includeInactive, CancellationToken cancellationToken)
    {
        // AsNoTracking: this list is read-only, so EF Core doesn't need to watch it for changes (faster).
        var query = _db.Products.AsNoTracking();

        if (categoryId != null)
        {
            query = query.Where(p => p.CategoryId == categoryId);
        }

        if (!includeInactive)
        {
            query = query.Where(p => p.IsActive);
        }

        return await query.OrderBy(p => p.NameEn).ToListAsync(cancellationToken);
    }

    public async Task<Product?> GetByIdAsync(Guid productId, CancellationToken cancellationToken)
    {
        // Tracked on purpose (no AsNoTracking): services change this product and then save it.
        return await _db.Products.FirstOrDefaultAsync(p => p.Id == productId, cancellationToken);
    }

    public void Add(Product product)
    {
        _db.Products.Add(product);
    }
}
```

`backend/src/FosolHat.Infrastructure/Catalog/CategoryRepository.cs`

```csharp
using FosolHat.Domain.Catalog;
using FosolHat.Application.Catalog.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Catalog;

public class CategoryRepository : ICategoryRepository
{
    private readonly CatalogDbContext _db;

    public CategoryRepository(CatalogDbContext db)
    {
        _db = db;
    }

    public async Task<List<Category>> ListAsync(CancellationToken cancellationToken)
    {
        return await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.NameEn)
            .ToListAsync(cancellationToken);
    }

    public async Task<Category?> GetByIdAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        return await _db.Categories.FirstOrDefaultAsync(c => c.Id == categoryId, cancellationToken);
    }

    public async Task<bool> ExistsAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        return await _db.Categories.AnyAsync(c => c.Id == categoryId, cancellationToken);
    }

    public async Task<bool> NameExistsAsync(string nameEn, Guid? exceptCategoryId, CancellationToken cancellationToken)
    {
        var name = nameEn.Trim().ToLower();

        // When exceptCategoryId is null (creating), EF Core turns "c.Id != null" into "always true",
        // so every category is compared. When updating, the category being edited is skipped.
        return await _db.Categories.AnyAsync(
            c => c.NameEn.ToLower() == name && c.Id != exceptCategoryId,
            cancellationToken);
    }

    public void Add(Category category)
    {
        _db.Categories.Add(category);
    }
}
```

## 8. Table configuration

Explicit plural snake_case table names, max lengths, enums as strings, required foreign keys.

`backend/src/FosolHat.Infrastructure/Catalog/ProductConfiguration.cs`

```csharp
using FosolHat.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Catalog;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.NameBn).HasMaxLength(150);
        builder.Property(p => p.NameEn).HasMaxLength(150);
        builder.Property(p => p.Unit).HasConversion<string>().HasMaxLength(20);

        // A category that still has products cannot be deleted.
        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(p => p.CategoryId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
```

## 9. Controller

Depends on the service interface. One service call per action; return Ok / CreatedAtAction / NoContent. List every status code the action can return. Protect it with `[Authorize(Roles = Roles.X)]` from `FosolHat.Application.Common.Roles`.

`backend/src/FosolHat.Api/Controllers/Catalog/AdminProductsController.cs`

```csharp
using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Catalog.Services;
using FosolHat.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Catalog;

/// <summary>
/// Admin endpoints for the product master list (what Fosol Hat can sell).
/// Weekly prices are not here; they will belong to price lists per cycle.
/// </summary>
[ApiController]
[Route("admin/products")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminProductsController : ControllerBase
{
    private readonly IProductService _productService;

    public AdminProductsController(IProductService productService)
    {
        _productService = productService;
    }

    /// <summary>Lists products, ordered by English name.</summary>
    /// <param name="categoryId">Only products in this category. Leave empty for all categories.</param>
    /// <param name="includeInactive">Also return deactivated products. Default: false.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<ProductDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ProductDto>>> GetAll(
        [FromQuery] Guid? categoryId,
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        var products = await _productService.GetAllAsync(categoryId, includeInactive, cancellationToken);
        return Ok(products);
    }

    /// <summary>Gets one product, active or not.</summary>
    /// <response code="404">`product.not_found`: no product with this id.</response>
    [HttpGet("{productId:guid}")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> Get(Guid productId, CancellationToken cancellationToken)
    {
        var product = await _productService.GetAsync(productId, cancellationToken);
        return Ok(product);
    }

    /// <summary>Creates a product. New products are active.</summary>
    /// <response code="201">Created. The Location header points to the new product.</response>
    /// <response code="400">A name is missing or too long, or the unit is not Kg, Piece or Dozen.</response>
    /// <response code="404">`category.not_found`: the category does not exist.</response>
    [HttpPost]
    [ProducesResponseType<ProductDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> Create(SaveProductRequest request, CancellationToken cancellationToken)
    {
        var product = await _productService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { productId = product.Id }, product);
    }

    /// <summary>Changes a product's names, category or unit.</summary>
    /// <response code="400">A name is missing or too long, or the unit is not Kg, Piece or Dozen.</response>
    /// <response code="404">`product.not_found` or `category.not_found`.</response>
    [HttpPut("{productId:guid}")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> Update(Guid productId, SaveProductRequest request, CancellationToken cancellationToken)
    {
        var product = await _productService.UpdateAsync(productId, request, cancellationToken);
        return Ok(product);
    }

    /// <summary>Hides a product from buyers. Products are never deleted, because old orders still point to them.</summary>
    /// <response code="404">`product.not_found`: no product with this id.</response>
    [HttpPost("{productId:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid productId, CancellationToken cancellationToken)
    {
        await _productService.DeactivateAsync(productId, cancellationToken);
        return NoContent();
    }

    /// <summary>Makes a deactivated product available again.</summary>
    /// <response code="404">`product.not_found`: no product with this id.</response>
    [HttpPost("{productId:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(Guid productId, CancellationToken cancellationToken)
    {
        await _productService.ActivateAsync(productId, cancellationToken);
        return NoContent();
    }
}
```

## 10. Registration

One file per layer. Add your business area's lines next to Catalog's.

`backend/src/FosolHat.Infrastructure/DependencyInjection.cs` (inside `AddInfrastructure`): the DbContext, the unit of work (same DbContext instance) and the repositories, each against its interface.

```csharp
        // ---------- Catalog ----------
        services.AddDbContext<CatalogDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", CatalogDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        // The unit of work must be the SAME DbContext instance the repositories use in this request,
        // otherwise SaveChangesAsync would save a different (empty) context.
        services.AddScoped<ICatalogUnitOfWork>(provider => provider.GetRequiredService<CatalogDbContext>());
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
```

In the same file, add the new DbContext to `MigrateDatabaseAsync`, so Development creates its tables on startup:

```csharp
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
```

`backend/src/FosolHat.Application/DependencyInjection.cs` (inside `AddApplication`): the services, and the area's runtime settings if it has any.

```csharp
        // Catalog
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();

        // Identity
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        AddRuntimeSettings(services, IdentityRuntimeSettings.All);
```
## 11. Tests: entities and services

Entity tests need nothing. Service tests replace repositories with NSubstitute fakes, so they run without a database.

The test projects already exist: `FosolHat.Domain.Tests` (references Domain only) and `FosolHat.Application.Tests` (references Application, plus NSubstitute). Add a folder per business area.

`backend/tests/FosolHat.Domain.Tests/Catalog/ProductTests.cs`

```csharp
using FosolHat.Domain.Catalog;
using Xunit;

namespace FosolHat.Domain.Tests.Catalog;

public class ProductTests
{
    private static Product CreateProduct()
    {
        return new Product(" টমেটো ", " Tomato ", Guid.NewGuid(), ProductUnit.Kg);
    }

    [Fact]
    public void New_product_is_active_and_names_are_trimmed()
    {
        var product = CreateProduct();

        Assert.True(product.IsActive);
        Assert.Equal("টমেটো", product.NameBn);
        Assert.Equal("Tomato", product.NameEn);
    }

    [Fact]
    public void Deactivate_hides_the_product_and_activate_shows_it_again()
    {
        var product = CreateProduct();

        product.Deactivate();
        Assert.False(product.IsActive);

        product.Activate();
        Assert.True(product.IsActive);
    }

    [Fact]
    public void Update_changes_all_editable_fields()
    {
        var product = CreateProduct();
        var newCategoryId = Guid.NewGuid();

        product.Update("ডিম", "Egg", newCategoryId, ProductUnit.Dozen);

        Assert.Equal("ডিম", product.NameBn);
        Assert.Equal("Egg", product.NameEn);
        Assert.Equal(newCategoryId, product.CategoryId);
        Assert.Equal(ProductUnit.Dozen, product.Unit);
    }
}
```

`backend/tests/FosolHat.Application.Tests/Catalog/CategoryServiceTests.cs`

```csharp
using FosolHat.Application.Catalog.Dtos;
using FosolHat.Domain.Catalog;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Catalog.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Catalog;

public class CategoryServiceTests
{
    private readonly ICategoryRepository _categoryRepository = Substitute.For<ICategoryRepository>();
    private readonly ICatalogUnitOfWork _unitOfWork = Substitute.For<ICatalogUnitOfWork>();
    private readonly CategoryService _categoryService;

    public CategoryServiceTests()
    {
        _categoryService = new CategoryService(_categoryRepository, _unitOfWork);
    }

    [Fact]
    public async Task Create_adds_the_category_and_saves()
    {
        var request = new SaveCategoryRequest("সবজি", "Vegetables", 1);

        var result = await _categoryService.CreateAsync(request, CancellationToken.None);

        Assert.Equal("Vegetables", result.NameEn);
        _categoryRepository.Received(1).Add(Arg.Is<Category>(c => c.NameEn == "Vegetables"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_with_a_name_that_is_taken_is_not_allowed()
    {
        _categoryRepository.NameExistsAsync("Vegetables", null, Arg.Any<CancellationToken>()).Returns(true);
        var request = new SaveCategoryRequest("সবজি", "Vegetables", 1);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _categoryService.CreateAsync(request, CancellationToken.None));

        Assert.Equal("category.name_taken", error.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_of_a_missing_category_returns_not_found()
    {
        var request = new SaveCategoryRequest("সবজি", "Vegetables", 1);

        var error = await Assert.ThrowsAsync<NotFoundException>(
            () => _categoryService.UpdateAsync(Guid.NewGuid(), request, CancellationToken.None));

        Assert.Equal("category.not_found", error.Code);
    }
}
```

## 12. Entity with business rules and child rows (Order example)

For modules with real rules (Ordering, Money, Cycles, Supply). The service, repository and controller follow sections 4-9; only the entity, its child rows, their configuration and the tests differ.

### 12.1 Entity with rules

Properties have private setters. The only way to change an order is to call a method, and each method checks the rules first and throws BusinessRuleException if a rule is broken. Pass `now` in as a parameter so tests can control time.

`backend/src/FosolHat.Domain/Ordering/Order.cs`

```csharp
using FosolHat.Domain.Common;

namespace FosolHat.Domain.Ordering;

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

### 12.2 Child entity

The constructor and setters are internal, so only Order can create or change its lines.

`backend/src/FosolHat.Domain/Ordering/OrderLine.cs`

```csharp
using FosolHat.Domain.Common;

namespace FosolHat.Domain.Ordering;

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

`backend/src/FosolHat.Domain/Ordering/OrderStatus.cs`

```csharp
namespace FosolHat.Domain.Ordering;

public enum OrderStatus
{
    Draft,
    Skipped,
    Cancelled,
    Locked,
}
```

### 12.3 Configuration with child rows

One file per entity. Explicit plural snake_case table names, required foreign keys, explicit decimal precision, enums stored as strings.

`backend/src/FosolHat.Infrastructure/Ordering/OrderConfiguration.cs`

```csharp
using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Ordering;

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

`backend/src/FosolHat.Infrastructure/Ordering/OrderLineConfiguration.cs`

```csharp
using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Ordering;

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

### 12.4 Tests for the rules

Test every rule: the allowed case and the rejected case. These need no database and run in milliseconds.

`backend/tests/FosolHat.Domain.Tests/Ordering/OrderTests.cs`

```csharp
using FosolHat.Domain.Ordering;
using FosolHat.Domain.Common;
using Xunit;

namespace FosolHat.Domain.Tests.Ordering;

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
