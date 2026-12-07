# Fosol Hat backend: developer guide

Start here if you are new to the backend. It explains how to run it, how the code is organised, and how to add a feature. For the business side (weekly cycle, orders, money flows) read [../architecture.md](../architecture.md).

**Contents**
1. [Run it on your machine](#1-run-it-on-your-machine)
2. [The big picture](#2-the-big-picture)
3. [Inside a module](#3-inside-a-module)
4. [One request, step by step](#4-one-request-step-by-step)
5. [Adding a feature](#5-adding-a-feature)
6. [Errors and error codes](#6-errors-and-error-codes)
7. [Logging](#7-logging)
8. [Database and migrations](#8-database-and-migrations)
9. [Tests](#9-tests)
10. [Rules the build checks for you](#10-rules-the-build-checks-for-you)
11. [Code style](#11-code-style)
12. [Troubleshooting](#12-troubleshooting)
13. [Module documentation](#13-module-documentation)

---

## 1. Run it on your machine

**You need:** the .NET 10 SDK, Docker Desktop, and Git.

```powershell
# 1. Start PostgreSQL (from the repo root)
docker compose up -d

# 2. Restore the EF Core command-line tool (once, from backend/)
cd backend
dotnet tool restore

# 3. Build and run the tests
dotnet build
dotnet test

# 4. Run the API
dotnet run --project src/FosolHat.Api --launch-profile http
```

- The API runs at **http://localhost:5080**.
- Open **http://localhost:5080/scalar** to see every endpoint and try it in the browser.
- In Development the API creates or updates the database tables on startup (migrations), so there's no manual database step.
- PostgreSQL runs in Docker on port **5433** (database `fosolhat`, user `fosolhat`, password `fosolhat_dev`, for local use only). We use 5433 because many machines already have a PostgreSQL on 5432.

**Log in locally** (most endpoints need a token):
1. In Scalar, call `POST /auth/otp/request` with `{ "phoneNumber": "01700000000" }`. This number becomes **Admin** on its first login (Development only).
2. No SMS is sent in Development. Find the code in the API console: `Login code for +8801700000000: 123456`.
3. Call `POST /auth/otp/verify` with the number and the code. Copy `accessToken` from the response.
4. Paste it into Scalar's **Authentication → Bearer** box. It works for 15 minutes; then verify again, or call `/auth/refresh`.

Any other number logs in as a **Buyer**. Details: [Identity README](../../backend/src/FosolHat.Modules.Identity/README.md).

## 2. The big picture

The backend is a **modular monolith**:
- **Monolith:** one ASP.NET Core application, deployed once, with one PostgreSQL database.
- **Modular:** the code is split into **modules**, one per business area. Each module owns its own tables, in its own database schema.

| Module | Business area | Status |
|---|---|---|
| [Identity](../../backend/src/FosolHat.Modules.Identity/README.md) | Login (phone + OTP), users, organizations, roles | **Done (login, tokens, roles, admin users)**; organizations next |
| [Catalog](../../backend/src/FosolHat.Modules.Catalog/README.md) | Products and categories | **Done (admin API)** |
| [Cycles](../../backend/src/FosolHat.Modules.Cycles/README.md) | Weekly order cycles, cut-off times | Not started |
| [Ordering](../../backend/src/FosolHat.Modules.Ordering/README.md) | Standing orders, weekly orders | Not started |
| [Supply](../../backend/src/FosolHat.Modules.Supply/README.md) | Hubs, farmers, allocations, harvest | Not started |
| [Fulfillment](../../backend/src/FosolHat.Modules.Fulfillment/README.md) | Crates, shipments, deliveries | Not started |
| [Money](../../backend/src/FosolHat.Modules.Money/README.md) | Wallets, ledger, invoices, payouts | Not started |
| [Notifications](../../backend/src/FosolHat.Modules.Notifications/README.md) | SMS and WhatsApp messages | Not started |
| [Support](../../backend/src/FosolHat.Modules.Support/README.md) | Complaints | Not started |
| [Settings](../../backend/src/FosolHat.Modules.Settings/README.md) | Runtime settings admins change without a restart (feature switches, limits) | **Done** |

**Why modules?** Think of them as departments. Accounts (Money) doesn't open the Orders department's filing cabinet; it asks, or gets a message. In code, that means **a module never reads or writes another module's tables or classes**. A change in one module can't quietly break another.

**Projects in `backend/`:**

```
backend/
├── FosolHat.slnx                    # the solution: open this in your IDE
├── Directory.Build.props            # settings shared by all projects (.NET 10, nullable, warnings = errors)
├── global.json                      # pins the .NET SDK and the test runner
├── dotnet-tools.json                # local tools (dotnet-ef)
├── src/
│   ├── FosolHat.Api/                # starts the app: Program.cs, error handling, settings
│   ├── FosolHat.Modules.<Name>/     # one project per module (see table above)
│   ├── FosolHat.Contracts/          # the few things modules share with each other (events, IAppSettings), folder per module
│   └── FosolHat.SharedKernel/       # tiny shared basics: Entity base class, exception types, Roles, ICurrentUser
└── tests/
    ├── FosolHat.ArchitectureTests/  # checks the structure rules (section 10)
    └── FosolHat.Modules.<Name>.Tests/  # tests for each module
```

## 3. Inside a module

Every module has the same folders. Each folder has one job:

```
FosolHat.Modules.Catalog/
├── Controllers/    HTTP: receive the request, call a service, return the response
├── Services/       IProductService + ProductService: the steps of each feature (use case)
├── Repositories/   interfaces only: IProductRepository, ICatalogUnitOfWork
├── Data/           EF Core: CatalogDbContext, repository implementations, table configurations, Migrations/
├── Entities/       the business objects and their rules (Product, Category)
├── Dtos/           the JSON shapes the API sends and receives
├── CatalogModule.cs   registers all of the above in dependency injection
└── README.md       what this module does: read it first
```

A restaurant comparison:

| Folder | Role | Never does |
|---|---|---|
| Controllers | **Waiter**: takes the order, brings the result | Cooking (business logic), going to the storeroom (database) |
| Services | **Manager**: decides the steps for each request | Talks to the database directly; asks the storekeeper |
| Repositories + Data | **Storekeeper**: fetches and stores things | Business decisions |
| Entities | **The rulebook**: "an order can't change after cut-off" | Knows nothing about the web or the database |

**Interfaces (SOLID).** Controllers know only `IProductService`, services know only `IProductRepository` and `ICatalogUnitOfWork`, and only `Data/` knows EF Core. That's why a service can be tested with fake repositories (no database), and why the database code can change without touching services.

**Unit of work.** Repositories load and add objects, but don't save. At the end of a use case, the service calls `_unitOfWork.SaveChangesAsync()` once, so all changes are written together in one transaction. The module's DbContext *is* the unit of work.

## 4. One request, step by step

`POST /admin/products/{id}/deactivate`:

```
1. AdminProductsController.Deactivate(id)
       → _productService.DeactivateAsync(id)                  (IProductService)
2. ProductService.DeactivateAsync
       → _productRepository.GetByIdAsync(id)                  (IProductRepository)
         not found? → throw NotFoundException("product.not_found")
3.     → product.Deactivate()                                 (entity changes itself)
4.     → _unitOfWork.SaveChangesAsync()                       (ICatalogUnitOfWork → one UPDATE)
5. Controller returns NoContent()                             → HTTP 204
   If step 2 threw: AppExceptionHandler (FosolHat.Api)        → HTTP 404 JSON error
```

## 5. Adding a feature

The detailed checklist (with all the pitfalls) is in the `backend-module` skill: [`.claude/skills/backend-module/SKILL.md`](../../.claude/skills/backend-module/SKILL.md). Complete example code for every file type is in its [`references/templates.md`](../../.claude/skills/backend-module/references/templates.md).

Short version. Work inside-out, so each step only needs the previous ones:

1. **Entity**: add the data and a method holding the rule. Break a rule → `throw new BusinessRuleException("order.cutoff_passed", "...")`.
2. **Entity test**: allowed case + each rejected case.
3. **DTOs**: request record (with validation attributes) and response record (with `From(entity)`).
4. **Repository**: add the query method to the interface (`Repositories/`) and implement it (`Data/`).
5. **Service**: add the method to the interface and the class: load → entity method → save → DTO.
6. **Service test** with fake repositories (NSubstitute).
7. **Controller action**: one service call, plus `ProducesResponseType` and `///` comments (they appear in Scalar).
8. **Register** new classes in `<Module>Module.cs`.
9. **Migration** if tables changed (section 8).
10. **Update the module's README.md**: new endpoints, rules, error codes or tables.

**Git:** every feature has its own branch (`feature/<name>`), and changes go into `main` through a pull request. See [CLAUDE.md](../../CLAUDE.md).

**Switches and limits admins may want to change** (a feature on/off, "max 5 attempts", "wait 60 seconds"): make them **runtime settings** instead of constants. Declare them in your module, register them, and read them with `IAppSettings`; they then appear in `/admin/settings`. How-to: [Settings README](../../backend/src/FosolHat.Modules.Settings/README.md#adding-a-setting-to-your-module). Secrets and connection strings stay in `appsettings.json`.

## 6. Errors and error codes

Services and entities **throw** these exceptions (from `FosolHat.SharedKernel`). `AppExceptionHandler` in `FosolHat.Api` turns them into JSON responses:

| Exception | HTTP | When |
|---|---|---|
| `BadRequestException` | 400 | The input is wrong in a way the DTO attributes couldn't check |
| `UnauthorizedException` | 401 | Login failed or a token is invalid (wrong code, expired refresh token) |
| `ForbiddenException` | 403 | The user is known but may not do this (blocked account, not their record) |
| `NotFoundException` | 404 | The record doesn't exist |
| `BusinessRuleException` | 409 | The request is valid, but a business rule forbids it (cut-off passed, name taken) |
| `TooManyRequestsException` | 429 | Asked too often (a new SMS code within a minute) |
| `DbUpdateConcurrencyException` (EF Core) | 409 `request.conflict` | Two requests changed the same versioned row at the same moment; the second one loses and can retry |
| *(invalid request body)* | 400 | Automatic, from the validation attributes on request DTOs |
| *(no token / wrong role)* | 401 / 403 | Automatic, from `[Authorize]` (see below) |
| *(anything else)* | 500 | A bug; the details are in the server log |

Response body (standard "problem details" format):

```json
{ "status": 409, "title": "category.name_taken", "detail": "A category named 'Vegetables' already exists." }
```

- **`title` is the error code**: lower_snake_case, `<entity>.<reason>`. It never changes, so the frontend uses it to show a Bangla or English message.
- `detail` is for developers and logs.

Each module's README lists its error codes.

### Login and permissions

Apps send `Authorization: Bearer <access token>` (from `/auth/otp/verify`). The API checks the token on every request; the Identity module sets this up.

**Protect a controller** with a role from `FosolHat.SharedKernel.Roles` (never type the role as a string):

```csharp
[ApiController]
[Route("admin/products")]
[Authorize(Roles = Roles.OpsOrAdmin)]     // or Roles.Admin, Roles.HubAgent, ...; [Authorize] = any logged-in user
public class AdminProductsController : ControllerBase
```

**Check ownership in the service**, not the controller. A role says what *kind* of user is calling; it doesn't say the order belongs to them. Inject `ICurrentUser` (SharedKernel):

```csharp
public OrderService(IOrderRepository orderRepository, ICurrentUser currentUser, ...)

if (order.BuyerId != _currentUser.UserId)
{
    throw new ForbiddenException("order.not_yours", "This order belongs to another buyer.");
}
```

Services never use `HttpContext`. `ICurrentUser` is implemented in the Api project, so in tests you replace it with `Substitute.For<ICurrentUser>()`.

## 7. Logging

We use **Serilog**. It's set up once in `FosolHat.Api` (`Program.cs` and the `"Serilog"` section of `appsettings.json`). Modules just use the normal .NET `ILogger<T>`, and Serilog writes what they log.

**Where logs go** (folders relative to `src/FosolHat.Api/` when run locally; `logs/` is git-ignored):

| Output | What's in it | Kept for |
|---|---|---|
| Console | Everything at Information and above | |
| `logs/fosolhat-YYYYMMDD.log` | Everything at Information and above: one line per HTTP request, rejected requests (404/409 with their error code), startup, and SQL in Development | 30 days |
| `logs/errors/fosolhat-errors-YYYYMMDD.log` | **Only Error and Fatal**: every unexpected exception with its stack trace, request path and trace id, plus startup crashes | 90 days |

A new file starts every day, or at 100 MB.

**What gets logged automatically:**
- **Every request:** `HTTP POST /admin/categories responded 409 in 104 ms`. 5xx responses are logged at Error.
- **Every unexpected exception (a bug)** goes to the error file with its full stack trace. You don't need to catch and log it yourself; just let it throw.
- **Expected errors** (`NotFoundException`, `BusinessRuleException`, `ForbiddenException`) are logged at **Information**, not Error, by `AppExceptionHandler`: `Request rejected with 409 category.name_taken: ...`. They're normal business outcomes, so they don't fill the error file.
- **A crash during startup** (for example, the database is down) is written to the error file as Fatal, and the process exits with code 1.

**Trace ids.** Each line has `(trace 1066914c…)`. All lines from the same request share the same trace id, so to see everything about one failed request, search the log for its trace id. OpenTelemetry uses the same ids.

**Logging from your own code:**

```csharp
public class ProductService : IProductService
{
    private readonly ILogger<ProductService> _logger;
    // ... inject ILogger<ProductService> in the constructor like any other dependency

    _logger.LogInformation("Product {ProductId} deactivated", productId);
}
```

- Use **message templates** with `{Names}`, not string interpolation (`$"..."`). Serilog stores `ProductId` as a searchable field.
- Pick the level:
  - `LogDebug`: detail useful while developing; shown only in Development for our code.
  - `LogInformation`: a normal business event worth recording (payout batch created).
  - `LogWarning`: something odd, but handled (SMS provider slow, retrying).
  - `LogError`: something failed and someone should look at it. Usually you don't need this, because unhandled exceptions are logged for you.
- **Never log secrets or personal data:** OTP codes, passwords, tokens, full phone numbers, bKash numbers, NIDs. (The one exception is `LogOtpSender`, which logs login codes on purpose, and only runs in Development.)

**Changing what's logged** without changing code: edit `"MinimumLevel"` in `appsettings.json` (or `appsettings.Development.json` for your machine). For example, `"Microsoft.EntityFrameworkCore.Database.Command": "Information"` shows every SQL query; it's on in Development only.

**OpenTelemetry later.** Logs already carry trace ids and structured fields. Adding OpenTelemetry means adding an OpenTelemetry output to the `"WriteTo"` list (package `Serilog.Sinks.OpenTelemetry`) plus tracing and metrics in `Program.cs`. Code that uses `ILogger<T>` won't change.

## 8. Database and migrations

- **One PostgreSQL database, one schema per module** (`catalog.products`, `ordering.orders`). Table and column names are `snake_case`, automatically.
- **Each module has its own DbContext and its own migrations**, in `Data/Migrations/`.
- **IDs** are GUIDs created in C# (`Entity` base class), not by the database.

**Changing tables:**

```powershell
# from backend/
dotnet ef migrations add <WhatChanged> `
  --project src/FosolHat.Modules.<Module> `
  --startup-project src/FosolHat.Api `
  --context <Module>DbContext `
  --output-dir Data/Migrations
```

Then **open the generated migration and read it**. Check table names, nullable columns, string lengths and decimal precision. The next API start (Development) applies it.

To undo the last migration before it's merged: `dotnet ef migrations remove --project ... --startup-project ... --context ...`.

**Look at the data:**

```powershell
docker exec -it fosolhat-postgres-1 psql -U fosolhat -d fosolhat
# \dt catalog.*        list Catalog tables
# select * from catalog.products;
```

## 9. Tests

```powershell
dotnet test            # from backend/: runs everything
```

| Kind | Where | Needs a database? | Example |
|---|---|---|---|
| Architecture tests | `tests/FosolHat.ArchitectureTests` | No | "Controllers don't use the database directly" |
| Entity tests | `tests/FosolHat.Modules.<Name>.Tests` | No | "Skip after cut-off is not allowed" |
| Service tests | same project | No (fake repositories with NSubstitute) | "Create with a taken name returns category.name_taken" |

Test names are sentences (`Deactivate_marks_the_product_inactive_and_saves`). A failing test should tell you what broke without opening it.

## 10. Rules the build checks for you

`FosolHat.ArchitectureTests` fail the build if someone breaks the structure:

| Test | Rule |
|---|---|
| `Entities_do_not_use_the_database_web_or_services` | Entities are plain C# |
| `Controllers_do_not_use_the_database_directly` | Controllers use services only (no repositories, no EF Core) |
| `Services_use_repository_interfaces_not_the_database` | Services and repository interfaces don't touch EF Core or `Data/` |
| `Dtos_do_not_use_web_or_database_types` | DTOs are plain records |
| `Modules_do_not_reference_other_modules` | No module uses another module's code |
| `Contracts_reference_only_the_shared_kernel` / `Shared_kernel_references_no_other_project` | Shared projects stay small and independent |

If one fails, **move the code to the right layer**; don't change the test.

## 11. Code style

The main rule: **a developer with about 2 years of experience must be able to read the code.**

- Constructor injection into `private readonly` fields, block bodies `{ }`, and `if` statements instead of clever one-liners.
- Full names: `productRepository`, `cancellationToken`.
- Interfaces for services, repositories, units of work and external providers (bKash, SMS). Not for entities or DTOs.
- No MediatR, AutoMapper or generic repositories.
- Always pass `CancellationToken` through, and get the time from the injected `TimeProvider`, never `DateTime.Now`.
- Warnings are errors: the build fails on any compiler warning.

**Comments:**
- Use `///` comments on controller actions, service and repository interfaces, DTOs and entities. They appear in IntelliSense and in Scalar, so write them for the person calling the code.
- Use `//` comments only where a reader would ask "why?": a workaround, a hidden rule, a surprising choice. Don't repeat what the code already says.

## 12. Troubleshooting

| Problem | Cause and fix |
|---|---|
| `password authentication failed for user "fosolhat"` | The API is talking to a different PostgreSQL. Check that the connection string in `appsettings.Development.json` uses port **5433** and that `docker compose up -d` is running. |
| API starts on port 5000 in `Production` | You ran it without the launch profile. Use `--launch-profile http`. |
| `Unable to connect` on startup | Docker Desktop isn't running, or the container stopped: `docker compose up -d`. |
| `dotnet ef` not found | Run `dotnet tool restore` in `backend/`. |
| API won't start: `Identity:Jwt:SigningKey must be at least 32 characters` or `No SMS sender is configured` | You're not running in Development (use `--launch-profile http`). Other environments need a real signing key (`Identity__Jwt__SigningKey`) and, later, an SMS gateway. |
| 401 on every endpoint in Scalar | No token, or it expired after 15 minutes. Log in again (section 1) and paste the new `accessToken`. |
| 403 on admin endpoints | Your user's role isn't allowed. Log in as `01700000000` (Admin in Development), or have an admin change your role. |
| 429 on `/auth/...` | Wait a minute: there's a 60-second wait between codes per number and a limit of 20 auth requests per minute per IP. |
| An NU1202 error when adding an EF package | You picked an 11.x version, which needs .NET 11. Use the **10.x** versions. |
| A 500 error when sending a request with validation attributes | Don't write `[property: Range(...)]` on record parameters; write `[Range(...)]`. |
| A request failed with 500 and you need to know why | Open today's file in `src/FosolHat.Api/logs/errors/`. The stack trace is there. Copy the trace id and search the main log for it to see the whole request. |
| Bangla text looks like `à¦Ÿà¦®` in PowerShell | Usually just the console's display encoding, not the data. Check in Scalar or the browser. |

## 13. Module documentation

Every module has a `README.md` next to its code, linked in the table in section 2. Read it before changing a module, and update it in the same pull request when you change endpoints, rules, error codes or tables.
