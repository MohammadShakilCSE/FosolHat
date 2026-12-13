---
name: backend-module
description: How to write Fosol Hat backend code in backend/ (ASP.NET Core, EF Core + PostgreSQL, Clean Architecture with four projects Domain → Application → Infrastructure → Api and one folder per business area inside each, SOLID with repository + unit-of-work interfaces). Covers adding a feature end to end (controller, service, repository, entity, DTO, table, migration, tests) and adding a new business area (module). Use it whenever the user asks to add or implement an API endpoint, controller, service, repository, entity, table, background job or module in the backend, or asks how backend code should be structured, even if they don't say "module".
---

# Writing Fosol Hat backend code

**The most important rule: a junior developer with about 2 years of experience must be able to read the code.** Use familiar ASP.NET Core patterns: constructor injection, interfaces, repositories, `if` statements and clear names. When choosing between clever and obvious, choose obvious.

Complete, working code for every file type is in [references/templates.md](references/templates.md). Sections 1–11 are the real Catalog code; section 12 shows an entity with business rules and child rows. Open it when you write the files, and copy its shape.

## How the backend is organised

One application, one PostgreSQL database, **Clean Architecture** with four projects. Dependencies point inward only:

```
   Api  ─────►  Application  ─────►  Domain
    │                ▲
    └──►  Infrastructure  (implements the interfaces declared in Application)
```

| Project | Holds | References |
|---|---|---|
| `src/FosolHat.Domain` | Entities with their business rules; `Common/`: `Entity` base class, `AppException`, `BusinessRuleException` (409) | nothing |
| `src/FosolHat.Application` | Services (use cases), DTOs, interfaces for repositories, unit of work and outside services; `Common/`: `Roles`, `ICurrentUser`, the other exceptions (`NotFoundException` 404, `ForbiddenException` 403, `UnauthorizedException` 401, `TooManyRequestsException` 429, `BadRequestException` 400), runtime settings (`Common/Settings/`) | Domain |
| `src/FosolHat.Infrastructure` | EF Core: one DbContext per business area (also its unit of work), repositories, table configurations, migrations; JWT and SMS implementations | Application |
| `src/FosolHat.Api` | Controllers, `Program.cs`, `Common/`: `AppExceptionHandler`, `HttpCurrentUser`, `AuthenticationSetup` (JWT + rate limit) | Application; Infrastructure only from `Program.cs` |

Inside every project there is **one folder per business area** (module): Identity, Catalog, Settings, and later Cycles, Ordering, Supply, Fulfillment, Money, Notifications, Support. Everything about Catalog:

```
FosolHat.Domain/Catalog/               Category.cs, Product.cs, ProductUnit.cs
FosolHat.Application/Catalog/
├── Dtos/                              CategoryDtos.cs, ProductDtos.cs
├── Interfaces/                        ICategoryRepository, IProductRepository, ICatalogUnitOfWork
└── Services/                          ICategoryService + CategoryService, IProductService + ProductService
FosolHat.Infrastructure/Catalog/       CatalogDbContext, CategoryRepository, CategoryConfiguration, ..., Migrations/
FosolHat.Api/Controllers/Catalog/      AdminCategoriesController, AdminProductsController
docs/modules/catalog.md                the documentation page
```

Namespaces follow folders: `FosolHat.Domain.Catalog`, `FosolHat.Application.Catalog.Services`, `FosolHat.Infrastructure.Catalog`, `FosolHat.Api.Controllers.Catalog`.

Registration is one file per layer: `FosolHat.Application/DependencyInjection.cs` (`AddApplication`: services, runtime settings) and `FosolHat.Infrastructure/DependencyInjection.cs` (`AddInfrastructure`: DbContexts, units of work, repositories, outside services; `MigrateDatabaseAsync` for Development). Both are called from `Program.cs`.

## One request, start to finish

```
POST /admin/products/{id}/deactivate
→ AdminProductsController.Deactivate     calls _productService.DeactivateAsync(...)    (IProductService)
→ ProductService.DeactivateAsync         _productRepository.GetByIdAsync(...)          (IProductRepository)
→ product.Deactivate()                   the entity changes itself; rules throw BusinessRuleException
→ _unitOfWork.SaveChangesAsync()         saves all changes in one transaction           (ICatalogUnitOfWork)
← controller returns NoContent()         → 204
   or an exception                       AppExceptionHandler → 404 / 409 JSON with a code like "product.not_found"
```

## The rules (SOLID in practice)

The architecture tests (`tests/FosolHat.ArchitectureTests/LayerArchitectureTests.cs`) check rules 1 to 5 automatically.

1. **Domain is plain C#.** No EF Core, ASP.NET Core or Microsoft.Extensions, and no reference to another project. Business rules are entity methods (`order.Skip(now)`), so each rule exists in one place.
2. **Application references only Domain.** Services depend on repository and unit-of-work interfaces, never on the DbContext or EF Core. That's the "D" in SOLID, and it's why services can be unit-tested with fakes.
3. **EF Core lives only in Infrastructure.** Repository implementations and the DbContext are the only classes that write queries.
4. **Controllers depend on service interfaces** (`IProductService`). They never touch repositories, Infrastructure or EF Core.
5. **A business area never uses another area's folder** (`Application/Ordering` never uses `Application/Money`, nor its tables). What every area shares lives in the `Common` folders. To **read** another area's data, the owning area offers a small read-only interface in `Application/Common` returning a plain record (not an entity), implemented in the owning area's Infrastructure folder: see `ICycleLookup` / `CycleInfo` and `Infrastructure/Cycles/CycleLookup.cs`. To **write** to or react to another area you need events (outbox), which don't exist yet: stop and ask the user instead of working around it.
6. **Controllers return DTOs, never entities**, so the database can change without breaking the website.

**Repositories: specific, not generic.**
- Make one repository per main entity, with only the methods services need: `GetByIdAsync`, `ListAsync(filters)`, `NameExistsAsync`, `Add`.
- Don't add a generic `IRepository<T>`, and don't expose `IQueryable`. Both let query logic leak back into services.
- Child rows (order lines) have no repository of their own; they're loaded and saved through their parent.

**Unit of work: one per business area.** `I<Area>UnitOfWork` (in `Application/<Area>/Interfaces/`) has `SaveChangesAsync`, and the area's DbContext implements it. Repositories only add, load and change things. The service decides when to save by calling the unit of work once at the end, so everything is saved together.

## Adding a feature to an existing business area

Follow this order. Each step only needs the previous ones.

1. **Entity** in `FosolHat.Domain/<Area>/`: add a method holding the rule, or a new entity class. Throw `BusinessRuleException("<entity>.<reason>", "message")` when a rule is broken. The code is lower_snake_case, like `order.cutoff_passed`, because the frontend translates it into Bangla or English.
2. **Entity test** in `tests/FosolHat.Domain.Tests/<Area>/`: one test for the allowed case and one for each rejected case.
3. **DTOs** in `FosolHat.Application/<Area>/Dtos/`: the request record(s), plus a response record with a static `From(entity)`.
4. **Repository:** add the query method to `Application/<Area>/Interfaces/I<Entity>Repository.cs` and implement it in `Infrastructure/<Area>/<Entity>Repository.cs`. For a new main entity, create both files, and add a `DbSet` plus an `<Entity>Configuration` in `Infrastructure/<Area>/`.
5. **Service** in `Application/<Area>/Services/`: add the method to `I<Entity>Service` and `<Entity>Service`: load via repository → entity method → `_unitOfWork.SaveChangesAsync` → `Dto.From(...)`. Throw `NotFoundException` when a record doesn't exist.
6. **Service test** in `tests/FosolHat.Application.Tests/<Area>/` with NSubstitute fakes (see templates §11) for each branch: success, not found, rule broken.
7. **Controller** in `FosolHat.Api/Controllers/<Area>/`: add an action that calls the service interface, plus `ProducesResponseType` for each possible status.
8. **Register** new classes: services in `Application/DependencyInjection.cs` (`services.AddScoped<IProductService, ProductService>();`), repositories in `Infrastructure/DependencyInjection.cs` (`services.AddScoped<IProductRepository, ProductRepository>();`).
9. **Migration**, if tables changed (see "Finish").
10. **Document it:**
    - Add `///` summaries to new controller actions (including a `<response code="...">` line per error code), interface methods, DTOs and entities. They appear in IntelliSense and in Scalar.
    - Update the area's page `docs/modules/<area>.md` (entities and rules, API table, error codes, database, files).
    - If the area was "not started", replace its planned page with real documentation, following `docs/modules/catalog.md`, and update the status table in `docs/backend/README.md`.
    - If endpoints or DTOs changed, regenerate the frontend API client: with the API running, `npm run api-client:update` in the repo root; commit `packages/api-client/openapi.json` and `src/schema.ts`, and run `npm run build --workspace apps/admin` to see what the change breaks.

## A new business area (module)

1. Create the folders: `Domain/<Area>/`, `Application/<Area>/{Dtos,Interfaces,Services}/`, `Infrastructure/<Area>/`, `Api/Controllers/<Area>/`, and test folders in `tests/FosolHat.Domain.Tests/<Area>/` and `tests/FosolHat.Application.Tests/<Area>/`. No new projects.
2. Create `Application/<Area>/Interfaces/I<Area>UnitOfWork.cs` and `Infrastructure/<Area>/<Area>DbContext.cs`. The DbContext implements the unit of work, uses its own schema (the area name in lowercase), keeps the `ValueGeneratedNever` loop, and **loads only the configurations in its own namespace** (`ApplyConfigurationsFromAssembly(..., type => type.Namespace == typeof(<Area>DbContext).Namespace)`), or it would create every area's tables in its schema. Copy from templates §6.
3. In `Infrastructure/DependencyInjection.cs`: register the DbContext (with its own `__ef_migrations_history` in its schema), the unit of work and the repositories (templates §10), and add the DbContext to `MigrateDatabaseAsync`.
4. In `Application/DependencyInjection.cs`: register the services, and the area's runtime settings if it has any.
5. Add `"<Area>"` to `ModuleNames` in `LayerArchitectureTests`.

## Style: keep it junior-friendly

- Use constructors with `private readonly` fields, not primary constructors. Use block bodies `{ }` for methods with logic.
- Use `if (x == null) throw new NotFoundException(...)` instead of `?? throw` chains or clever LINQ.
- Choose full, plain names: `productRepository`, `cancellationToken`, `existingLine`.
- Interfaces are for the boundaries above: services, repositories, unit of work, and external providers (bKash, SMS, …). The interface lives in Application, the implementation in Infrastructure. Don't add interfaces for entities, DTOs or configurations. Don't add base classes, MediatR, AutoMapper or "helpers" unless a real problem needs them.
- Comments come in two kinds:
  - `///` documentation, on the public surface listed in step 10 of "Adding a feature". Write it for the person calling the code.
  - `//` comments, only where a junior would ask "why?": a hidden rule, a workaround, a surprising choice. Never restate what the code says.

## Things that break silently if done wrong

- **Time:** services get the current time from the injected `TimeProvider` (`_timeProvider.GetUtcNow()`) and pass `now` into entity methods. Never `DateTime.Now`, because tests and scheduled jobs need control over time.
- **IDs** are created in C# (`Guid.CreateVersion7()` in `Entity`). Keep the `ValueGeneratedNever` loop in every DbContext, or EF Core will try to UPDATE new child rows and fail.
- **Configurations per DbContext:** all areas' configurations live in the one Infrastructure assembly. Each DbContext must filter them by namespace (see "A new business area"), or a migration will try to create other areas' tables.
- **Tracking:** `GetByIdAsync` must return a tracked entity (no `AsNoTracking`), or the changes won't be saved. Use `AsNoTracking()` only in list and read-only methods.
- **Validation attributes** on record parameters must not use `[property: Range(...)]`; with it, ASP.NET Core crashes with a 500. Write `[Range(...)]`. Add `[EnumDataType(typeof(X))]` to enum fields so a number like `7` is rejected.
- **Enums** travel as text (`"Kg"`) because of the `JsonStringEnumConverter` in `Program.cs`. Store them as text too: `HasConversion<string>()`.
- **Tables:** set `ToTable("plural_snake_case")` explicitly and `.IsRequired()` on required relationships (otherwise the foreign key becomes nullable). Set `HasMaxLength` on strings to match the DTO's `StringLength`. Money is `HasPrecision(12, 2)`, quantities `HasPrecision(12, 3)`.
- **Logging:** inject `ILogger<T>` and use message templates (`_logger.LogInformation("Payout batch {BatchId} created", batchId)`), never `$"..."` interpolation. Don't catch an exception just to log it: unhandled exceptions are already logged with their stack trace to the error file. Expected outcomes (`BusinessRuleException`, `NotFoundException`) are logged at Information by `AppExceptionHandler`. Never log OTP codes, tokens, passwords, phone, bKash or NID numbers. Details: `docs/backend/README.md` §7.
- **Two writers at once:** if users and a background job can change the same row (orders around cut-off, wallets), add `builder.Property<uint>("Version").IsRowVersion();` in the configuration. `AppExceptionHandler` turns an unhandled `DbUpdateConcurrencyException` into 409 `request.conflict`; catch it in the service only when you need a more specific error. The same goes for a unique index stopping a duplicate insert (two requests both checked "does it exist?" first): it also becomes 409 `request.conflict`, so keep the unique index as the real guard and the service check for the friendly message.
- **Switches and limits:** a feature on/off or a business number admins may want to change ("max 5 attempts") is a runtime setting, not a constant: declare a `BooleanSetting`/`IntegerSetting` in `Application/<Area>/<Area>RuntimeSettings.cs`, register its `All` list with `AddRuntimeSettings(...)` in `Application/DependencyInjection.cs`, and read it with `IAppSettings` (`Application/Common/Settings`). See `docs/modules/settings.md`. A switch that turns off a security feature also needs a lock in appsettings (like `Identity:AllowLoginWithoutOtp`).
- **Who can do what:** put `[Authorize(Roles = Roles.X)]` on every controller (constants from `FosolHat.Application.Common.Roles`, never a typed string; plain `[Authorize]` = any logged-in user). Roles don't prove ownership: in the service, inject `ICurrentUser` and check that the record belongs to the caller (`if (order.BuyerId != _currentUser.UserId) throw new ForbiddenException(...)`). Never use `HttpContext` in services. Organization membership isn't built yet; if a feature needs "the caller's organization", tell the user rather than inventing it.

## Finish

Run from `backend/`; both must pass:

```
dotnet build    # warnings count as errors
dotnet test     # architecture rules + entity and service tests
```

If tables changed, create a migration (the `dotnet-ef` tool is in the repo's tool manifest; run `dotnet tool restore` once):

```
dotnet ef migrations add <Name> --project src/FosolHat.Infrastructure --startup-project src/FosolHat.Api --context <Area>DbContext --output-dir <Area>/Migrations
```

Open the generated migration and check table names, nullability, max lengths and precision before keeping it. `dotnet ef migrations has-pending-model-changes --project src/FosolHat.Infrastructure --startup-project src/FosolHat.Api --context <Area>DbContext` confirms that the model and the migrations match.

To try it for real: `docker compose up -d` in the repo root starts PostgreSQL on port **5433**. Then run the API with the `http` launch profile; in Development it applies migrations on startup. Open http://localhost:5080/scalar to call the endpoints.
