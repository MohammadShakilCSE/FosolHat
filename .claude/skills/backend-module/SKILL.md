---
name: backend-module
description: How to write Fosol Hat backend code in backend/ (ASP.NET Core, EF Core + PostgreSQL, one project per business module, SOLID layering Controllers → Services → Repositories → Data with interfaces and a unit of work). Covers adding a feature end to end (controller, service, repository, entity, DTO, table, migration, tests) and creating a new module. Use it whenever the user asks to add or implement an API endpoint, controller, service, repository, entity, table, or module in the backend, or asks how backend code should be structured, even if they don't say "module".
---

# Writing Fosol Hat backend code

**The most important rule: a junior developer with about 2 years of experience must be able to read the code.** Use familiar ASP.NET Core patterns: constructor injection, interfaces, repositories, `if` statements and clear names. When choosing between clever and obvious, choose obvious.

Complete, working code for every file type is in [references/templates.md](references/templates.md). Sections 1–11 are the real Catalog module; section 12 shows an entity with business rules and child rows. Open it when you write the files, and copy its shape.

## How the backend is organised

The backend is one application with one PostgreSQL database. It is split into **modules**, one per business area: Identity, Catalog, Cycles, Ordering, Supply, Fulfillment, Money, Notifications, Support, plus Settings (runtime settings admins can change). Each module is one project, `src/FosolHat.Modules.<Name>/`, and owns its own tables in its own database schema (`catalog.products`, `ordering.orders`, …).

Inside each module, every folder has one job:

```
FosolHat.Modules.Catalog/
├── Controllers/    receives HTTP requests, calls a service interface, returns the result
├── Services/       IProductService + ProductService: the steps of each feature
├── Repositories/   interfaces only: IProductRepository, ICatalogUnitOfWork
├── Data/           EF Core: CatalogDbContext (also the unit of work), ProductRepository, table configurations, migrations
├── Entities/       the data + business rules (Product, Category)
├── Dtos/           what the API sends and receives
└── CatalogModule.cs   registers everything in dependency injection
```

Shared projects:
- `FosolHat.SharedKernel` holds the `Entity` base class (gives every entity a `Guid Id`), the exceptions (`NotFoundException` 404, `BusinessRuleException` 409, `ForbiddenException` 403, `UnauthorizedException` 401, `TooManyRequestsException` 429, `BadRequestException` 400), the `Roles` constants and `ICurrentUser`.
- `FosolHat.Contracts` holds the few things one module shares with another, such as event classes. Folders inside it are per module.
- `FosolHat.Api` starts the app. Its `AppExceptionHandler` turns those exceptions into JSON errors (404, 409, 403).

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

The architecture tests (`tests/FosolHat.ArchitectureTests`) check rules 1 to 5 automatically.

1. **Controllers depend on service interfaces** (`IProductService`). They never touch repositories, the DbContext or EF Core.
2. **Services depend on repository and unit-of-work interfaces**, never on the DbContext or EF Core. That's the "D" in SOLID, and it's why services can be unit-tested with fakes.
3. **EF Core lives only in `Data/`.** Repository implementations and the DbContext are the only classes that write queries.
4. **Entities are plain C#.** No EF Core, ASP.NET or services. Business rules are entity methods (`order.Skip(now)`), so each rule exists in one place.
5. **A module never references another module's project or tables.** Shared things go in `FosolHat.Contracts`. If the mechanism for that doesn't exist yet (events, outbox), stop and ask the user instead of working around it.
6. **Controllers return DTOs, never entities**, so the database can change without breaking the website.

**Repositories: specific, not generic.**
- Make one repository per main entity, with only the methods services need: `GetByIdAsync`, `ListAsync(filters)`, `NameExistsAsync`, `Add`.
- Don't add a generic `IRepository<T>`, and don't expose `IQueryable`. Both let query logic leak back into services.
- Child rows (order lines) have no repository of their own; they're loaded and saved through their parent.

**Unit of work: one per module.** `I<Module>UnitOfWork` has `SaveChangesAsync`, and the module's DbContext implements it. Repositories only add, load and change things. The service decides when to save by calling the unit of work once at the end, so everything is saved together.

## Adding a feature to an existing module

Follow this order. Each step only needs the previous ones.

1. **Entity:** add a method holding the rule, or a new entity class in `Entities/`. Throw `BusinessRuleException("<entity>.<reason>", "message")` when a rule is broken. The code is lower_snake_case, like `order.cutoff_passed`, because the frontend translates it into Bangla or English.
2. **Entity test** in `tests/FosolHat.Modules.<Module>.Tests/`: one test for the allowed case and one for each rejected case.
3. **DTOs** in `Dtos/`: the request record(s), plus a response record with a static `From(entity)`.
4. **Repository:** add the query method the service needs to `I<Entity>Repository` and implement it in `Data/<Entity>Repository.cs`. For a new main entity, create both files, and add a `DbSet` plus an `<Entity>Configuration` in `Data/`.
5. **Service:** add the method to `I<Entity>Service` and `<Entity>Service`: load via repository → entity method → `_unitOfWork.SaveChangesAsync` → `Dto.From(...)`. Throw `NotFoundException` when a record doesn't exist.
6. **Service test** with NSubstitute fakes (see templates §11) for each branch: success, not found, rule broken.
7. **Controller:** add an action that calls the service interface, plus `ProducesResponseType` for each possible status.
8. **Register** new interfaces in `<Module>Module.cs`, e.g. `services.AddScoped<IProductRepository, ProductRepository>();` and `services.AddScoped<IProductService, ProductService>();`.
9. **Migration**, if tables changed (see "Finish").
10. **Document it:**
    - Add `///` summaries to new controller actions (including a `<response code="...">` line per error code), interface methods, DTOs and entities. They appear in IntelliSense and in Scalar.
    - Update the module's `README.md` (entities and rules, API table, error codes, database, files).
    - If the module was "not started", replace its planned README with real documentation, following the Catalog README, and update the status table in `docs/backend/README.md`.

## A module's first database tables

All modules exist as empty projects. The first time one needs a database:

1. Add `Npgsql.EntityFrameworkCore.PostgreSQL` and `EFCore.NamingConventions` at their **10.x** versions (11.x requires .NET 11).
2. Create `Repositories/I<Module>UnitOfWork.cs` and `Data/<Module>DbContext.cs`. The DbContext implements the unit of work, uses its own schema (the module name in lowercase) and keeps the `ValueGeneratedNever` loop. Copy from templates §6.
3. Register the DbContext and the unit of work in `<Module>Module.cs` (templates §10).
4. In `src/FosolHat.Api/Program.cs`, add the DbContext to the development auto-migration block, next to `CatalogDbContext`.
5. Create a test project `tests/FosolHat.Modules.<Module>.Tests` (copy the Catalog one) and `dotnet sln add` it.

A brand new module (not one of the existing ones) also needs: its project added to `moduleAssemblies` and `Add<Name>Module(...)` in `Program.cs`; references from `FosolHat.Api` and `FosolHat.ArchitectureTests`; and `"<Name>"` added to `ModuleNames` in the architecture tests.

## Style: keep it junior-friendly

- Use constructors with `private readonly` fields, not primary constructors. Use block bodies `{ }` for methods with logic.
- Use `if (x == null) throw new NotFoundException(...)` instead of `?? throw` chains or clever LINQ.
- Choose full, plain names: `productRepository`, `cancellationToken`, `existingLine`.
- Interfaces are for the boundaries above: services, repositories, unit of work, and external providers (bKash, SMS, …). Don't add interfaces for entities, DTOs or configurations. Don't add base classes, MediatR, AutoMapper or "helpers" unless a real problem needs them.
- Comments come in two kinds:
  - `///` documentation, on the public surface listed in step 10 of "Adding a feature". Write it for the person calling the code.
  - `//` comments, only where a junior would ask "why?": a hidden rule, a workaround, a surprising choice. Never restate what the code says.

## Things that break silently if done wrong

- **Time:** services get the current time from the injected `TimeProvider` (`_timeProvider.GetUtcNow()`) and pass `now` into entity methods. Never `DateTime.Now`, because tests and scheduled jobs need control over time.
- **IDs** are created in C# (`Guid.CreateVersion7()` in `Entity`). Keep the `ValueGeneratedNever` loop in every DbContext, or EF Core will try to UPDATE new child rows and fail.
- **Tracking:** `GetByIdAsync` must return a tracked entity (no `AsNoTracking`), or the changes won't be saved. Use `AsNoTracking()` only in list and read-only methods.
- **Validation attributes** on record parameters must not use `[property: Range(...)]`; with it, ASP.NET Core crashes with a 500. Write `[Range(...)]`. Add `[EnumDataType(typeof(X))]` to enum fields so a number like `7` is rejected.
- **Enums** travel as text (`"Kg"`) because of the `JsonStringEnumConverter` in `Program.cs`. Store them as text too: `HasConversion<string>()`.
- **Tables:** set `ToTable("plural_snake_case")` explicitly and `.IsRequired()` on required relationships (otherwise the foreign key becomes nullable). Set `HasMaxLength` on strings to match the DTO's `StringLength`. Money is `HasPrecision(12, 2)`, quantities `HasPrecision(12, 3)`.
- **Logging:** inject `ILogger<T>` and use message templates (`_logger.LogInformation("Payout batch {BatchId} created", batchId)`), never `$"..."` interpolation. Don't catch an exception just to log it: unhandled exceptions are already logged with their stack trace to the error file. Expected outcomes (`BusinessRuleException`, `NotFoundException`) are logged at Information by `AppExceptionHandler`. Never log OTP codes, tokens, passwords, phone, bKash or NID numbers. Details: `docs/backend/README.md` §7.
- **Two writers at once:** if users and a background job can change the same row (orders around cut-off, wallets), add `builder.Property<uint>("Version").IsRowVersion();` in the configuration. In the service, catch `DbUpdateConcurrencyException` and throw a `BusinessRuleException`.
- **Switches and limits:** a feature on/off or a business number admins may want to change ("max 5 attempts") is a runtime setting, not a constant: declare a `BooleanSetting`/`IntegerSetting` in `<Module>RuntimeSettings`, register each with `services.AddSingleton<SettingDefinition>(...)`, read it with `IAppSettings` (Contracts). See `backend/src/FosolHat.Modules.Settings/README.md`. A switch that turns off a security feature also needs a lock in appsettings (like `Identity:AllowLoginWithoutOtp`).
- **Who can do what:** put `[Authorize(Roles = Roles.X)]` on every controller (constants from `FosolHat.SharedKernel.Roles`, never a typed string; plain `[Authorize]` = any logged-in user). Roles don't prove ownership: in the service, inject `ICurrentUser` and check that the record belongs to the caller (`if (order.BuyerId != _currentUser.UserId) throw new ForbiddenException(...)`). Never use `HttpContext` in services. Organization membership isn't built yet; if a feature needs "the caller's organization", tell the user rather than inventing it.

## Finish

Run from `backend/`; both must pass:

```
dotnet build    # warnings count as errors
dotnet test     # architecture rules + entity and service tests
```

If tables changed, create a migration (the `dotnet-ef` tool is in the repo's tool manifest; run `dotnet tool restore` once):

```
dotnet ef migrations add <Name> --project src/FosolHat.Modules.<Module> --startup-project src/FosolHat.Api --context <Module>DbContext --output-dir Data/Migrations
```

Open the generated migration and check table names, nullability, max lengths and precision before keeping it.

To try it for real: `docker compose up -d` in the repo root starts PostgreSQL on port **5433**. Then run the API with the `http` launch profile; in Development it applies migrations on startup. Open http://localhost:5080/scalar to call the endpoints.
