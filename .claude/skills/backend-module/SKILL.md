---
name: backend-module
description: How to write Fosol Hat backend code in backend/ (ASP.NET Core, EF Core + PostgreSQL, one project per business module, Controllers → Services → Entities → Data). Covers adding a feature end to end (controller, service, entity, DTO, table, tests) and creating a new module. Use it whenever the user asks to add or implement an API endpoint, controller, service, entity, table, or module in the backend, or asks how backend code should be structured, even if they don't say "module".
---

# Writing Fosol Hat backend code

**The most important rule: a junior developer with about 2 years of experience must be able to read the code.** Use familiar ASP.NET Core patterns, plain constructors, `if` statements and clear names. When choosing between clever and obvious, choose obvious.

Complete, working example code for every file type is in [references/templates.md](references/templates.md). Open it when you write the files, and copy its shape.

## How the backend is organised

The backend is one application with one PostgreSQL database. It is split into **modules**, one per business area: Identity, Catalog, Cycles, Ordering, Supply, Fulfillment, Money, Notifications, Support. Each module is one project, `src/FosolHat.Modules.<Name>/`, and owns its own tables in its own database schema (`ordering.orders`, `money.wallets`, …).

Inside each module, every folder has one job:

```
FosolHat.Modules.Ordering/
├── Controllers/   receives HTTP requests, calls a service, returns the result
├── Services/      the steps of each feature: load → call entity → save → return DTO
├── Entities/      the data + business rules ("can't change an order after cut-off")
├── Dtos/          what the API sends and receives
├── Data/          DbContext and table configuration (EF Core)
└── OrderingModule.cs   registers the module's services
```

Shared projects:
- `FosolHat.SharedKernel` holds the `Entity` base class (gives every entity a `Guid Id`) and the exceptions `NotFoundException`, `BusinessRuleException` and `ForbiddenException`.
- `FosolHat.Contracts` holds the few things one module shares with another, such as event classes. Folders inside it are per module.
- `FosolHat.Api` starts the app. Its `AppExceptionHandler` turns those exceptions into JSON errors (404, 409, 403).

## One request, start to finish

```
PATCH /orders/{id}/lines
→ OrdersController.SetLine          calls _orderService.SetLineAsync(...)
→ OrderService.SetLineAsync         loads the order from OrderingDbContext
→ order.SetLine(product, qty, now)  checks the rules, throws BusinessRuleException if broken
→ _db.SaveChangesAsync()            saves
← OrderDto                          controller returns Ok(dto) → 200
   or the exception                 AppExceptionHandler → 409 with { title: "order.cutoff_passed" }
```

## The five rules the folders protect

The architecture tests (`tests/FosolHat.ArchitectureTests`) check rules 1 to 4 automatically.

1. **Controllers never touch the database.** They call one service method and return `Ok(...)` or `NoContent()`. This is why a Hangfire job can reuse the same service.
2. **Business rules live in entity methods**, not in controllers or services. A service calls `order.Skip(now)` and does not check the cut-off itself. The rule then exists in one place and is tested once.
3. **Entities don't know about the database, the web, or services.** They're plain C# classes, so tests run without a database.
4. **A module never references another module's project or tables.** If Ordering needs something from Money, it goes through `FosolHat.Contracts`. If the mechanism for that doesn't exist yet (events, outbox), stop and ask the user instead of working around it.
5. **Never return an entity from a controller.** Map it to a DTO, so the database can change without breaking the website.

## Adding a feature to an existing module

Follow this order. Each step only needs the previous ones.

1. **Entity:** add a method holding the rule, or a new entity class in `Entities/`. Throw `BusinessRuleException("<entity>.<reason>", "message")` when a rule is broken. The code is lower_snake_case, for example `order.cutoff_passed`, because the frontend translates it into Bangla or English.
2. **Test the entity** in `tests/FosolHat.Modules.<Module>.Tests/`. Write one test for the allowed case and one for each rejected case.
3. **DTOs:** add the request and response records in `Dtos/`. Give the response DTO a static `From(entity)` method.
4. **Service:** add a method to the existing `<Entity>Service`, or create one for a new main entity: load → entity method → `SaveChangesAsync` → `Dto.From(...)`. Throw `NotFoundException` when the record doesn't exist.
5. **Data:** for a new entity, add a `DbSet` to the module's DbContext and an `<Entity>Configuration` file.
6. **Controller:** add an action that calls the service, plus `ProducesResponseType` attributes for each possible status.
7. **Register** a new service in `<Module>Module.cs` with `services.AddScoped<XService>();`.
8. **Migration**, if tables changed (see "Finish").

## Creating a new module

All nine modules already exist as empty projects. You only need this section for a brand new one, `<Name>`:

1. Copy an existing module's `.csproj` into `src/FosolHat.Modules.<Name>/`, then add `<Name>Module.cs` with `Add<Name>Module(...)`.
2. In `src/FosolHat.Api/Program.cs`, add `typeof(<Name>Module).Assembly` to `moduleAssemblies` and call `builder.Services.Add<Name>Module(builder.Configuration)`.
3. Reference the new project from `FosolHat.Api` and `FosolHat.ArchitectureTests`, and add `"<Name>"` to `ModuleNames` in the architecture tests.
4. Run `dotnet sln add` for the project and its test project.

The first time any module needs a database, add the packages `Npgsql.EntityFrameworkCore.PostgreSQL` and `EFCore.NamingConventions` at their **10.x** versions (11.x requires .NET 11). Then copy the DbContext and registration from the templates; the schema name is the module name in lowercase.

## Style: keep it junior-friendly

- Use constructors with `private readonly` fields, not primary constructors. Use block bodies `{ }`, not `=>` one-liners for methods with logic.
- Use `if (x == null) throw new NotFoundException(...)` instead of `?? throw` chains or clever LINQ.
- Choose full, plain names: `orderService`, `cancellationToken`, `existingLine`.
- Don't add interfaces, base classes, generic repositories, MediatR, AutoMapper or "helpers" unless a real problem needs them. Fewer files and less indirection beat flexibility we don't need yet.
- Write a comment only where a junior would ask "why?". The `ValueGeneratedNever` loop in the DbContext is the example.

## Things that break silently if done wrong

- **Time:** services use the injected `TimeProvider` (`_timeProvider.GetUtcNow()`) and pass `now` into entity methods. Never `DateTime.Now`, because tests and scheduled jobs need control over time.
- **IDs** are created in C# (`Guid.CreateVersion7()` in `Entity`). Keep the `ValueGeneratedNever` loop in every DbContext, or EF Core will try to UPDATE new child rows and fail.
- **Validation attributes** on record parameters must not use `[property: Range(...)]`; with it, ASP.NET Core crashes with a 500. Write `[Range(...)]`.
- **Tables:** set `ToTable("plural_snake_case")` explicitly, and use `.IsRequired()` on required relationships (otherwise the foreign key becomes nullable). Money is `HasPrecision(12, 2)`, quantities `HasPrecision(12, 3)`, enums `HasConversion<string>()`.
- **Read-only queries** use `.AsNoTracking()`. List endpoints use `.Select(x => new XDto(...))` instead of loading full entities.
- **Two writers at once:** if users and a background job can change the same row (orders around cut-off, wallets), add `builder.Property<uint>("Version").IsRowVersion();` in the configuration. In the service, catch `DbUpdateConcurrencyException` and throw a `BusinessRuleException`.
- **Who can do what:** put `[Authorize(Roles = "...")]` on controllers. Check in the service that the record belongs to the caller (for example, the order belongs to their organization). If the Identity module can't provide the current user yet, tell the user rather than inventing something.

## Finish

Run from `backend/`; both must pass:

```
dotnet build    # warnings count as errors
dotnet test     # architecture rules + entity tests
```

If tables changed, create a migration. The first time, this needs the `dotnet-ef` tool and the `Microsoft.EntityFrameworkCore.Design` package (10.x) in `FosolHat.Api`:

```
dotnet ef migrations add <Name> --project src/FosolHat.Modules.<Module> --startup-project src/FosolHat.Api --context <Module>DbContext --output-dir Data/Migrations
```

Open the generated migration and check table names, nullability and precision before keeping it.
