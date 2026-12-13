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
1. The first time, set a password: in Scalar, call `POST /auth/otp/request` with `{ "phoneNumber": "01700000000" }`, then `POST /auth/password/set` with the number, the code and a `newPassword`. This number becomes **Admin** when its account is created (Development only).
2. No SMS is sent in Development. Find the code in the API console: `Login code for +8801700000000: 123456`. (Setting a password always needs the code; logging in needs it only while `identity.otp.enabled` is on.)
3. After that, log in with `POST /auth/login/start` (number + password; sends a code) and `POST /auth/login` (number, password, code). Copy `accessToken` from the response.
4. Paste it into Scalar's **Authentication → Bearer** box. It works for 15 minutes; then log in again, or call `/auth/refresh`.

Any other number logs in as a **Buyer**. Details: [Identity](../modules/identity.md).

## 2. The big picture

The backend follows **Clean Architecture**: one ASP.NET Core application, one PostgreSQL database, and the code split into **four layers** (projects). Dependencies point inward only:

```
   Api  ─────►  Application  ─────►  Domain
    │                ▲
    └──►  Infrastructure  (implements the interfaces declared in Application)
```

| Layer | Project | What's in it | References |
|---|---|---|---|
| Domain | `FosolHat.Domain` | Entities and their business rules (Product, User, Cycle) | nothing |
| Application | `FosolHat.Application` | Use cases: services, DTOs, and the interfaces they need (repositories, unit of work, SMS sender) | Domain |
| Infrastructure | `FosolHat.Infrastructure` | EF Core: DbContexts, repositories, table configurations, migrations. JWT and SMS implementations | Application |
| Api | `FosolHat.Api` | Controllers, `Program.cs`, login setup, error handling | Application (+ Infrastructure, only in `Program.cs`) |

Inside each layer there is **one folder per business area**. Each area owns its own tables, in its own database schema:

| Business area | What it covers | Status |
|---|---|---|
| [Identity](../modules/identity.md) | Login (phone + OTP), users, organizations, roles | **Done (login, tokens, roles, admin users, organizations with staff)** |
| [Catalog](../modules/catalog.md) | Products, categories and weekly price lists | **Done (admin API, public product list, price lists)** |
| [Cycles](../modules/cycles.md) | Weekly order cycles, cut-off times | **Done (schedules, cycles, open/lock jobs)** |
| [Ordering](../modules/ordering.md) | Standing orders, weekly orders, farm boxes | **Done** (weekly orders per organization, standing orders, farm box subscriptions with weekly contents, lock at cut-off, prepaid hold, admin demand) |
| [Supply](../modules/supply.md) | Hubs, farmers, allocations, harvest | **Done** (hubs, agents, farmers and their crops, allocations with suggestions, harvest logs with private photos; field app; farmers' weekly SMS through Notifications) |
| [Fulfillment](../modules/fulfillment.md) | Crates, shipments, deliveries | **Started** (deliveries, packing with crate QR codes, driver hand-over with photo and GPS, truck shipments to Dhaka loaded by crate scan, with an SMS when the truck leaves and a printed loading list, morning and afternoon delivery slots) |
| [Money](../modules/money.md) | Wallets, ledger, invoices, payouts, reports | **Done** (double-entry ledger, buyer wallets with manual and online bKash/Nagad top-ups and delivery charges, farmer payout batches with bKash CSV, credit terms with limits, weekly invoices with reminders, printable invoices, aged-debt report, cycle reports) |
| [Notifications](../modules/notifications.md) | SMS and WhatsApp messages | **Started** (SMS outbox with retries, delivery SMS to buyers, weekly SMS to farmers, BulkSMSBD gateway shared with login codes); WhatsApp next |
| [Support](../modules/support.md) | Complaints | **Done** (complaints within 24 h with private photos, credit or reject, a report per product, hub and farmer; credits booked by Money, SMS by Notifications) |
| [Settings](../modules/settings.md) | Runtime settings admins change without a restart (feature switches, limits) | **Done** (API and the admin Settings page) |

**Why separate business areas?** Think of them as departments. Accounts (Money) doesn't open the Orders department's filing cabinet; it asks, or gets a message. In code, that means **an area's folder never uses another area's folder or tables**. Things every area shares live in the `Common` folders (`Domain/Common`: `Entity`, `BusinessRuleException`; `Application/Common`: `Roles`, `ICurrentUser`, the other exceptions, runtime settings).

**When one area needs to read another's data** (Catalog's price lists need to know whether a cycle is still open), the owning area offers a small read-only interface in `Application/Common` that returns a plain record, and implements it in its own Infrastructure folder. Example: `ICycleLookup` → `CycleInfo`, implemented by `Infrastructure/Cycles/CycleLookup.cs`. The reading area only sees the interface. Writes to another area go through events (outbox) later, never through such an interface.

**Files in `backend/`:**

```
backend/
├── FosolHat.slnx                    # the solution: open this in your IDE
├── Directory.Build.props            # settings shared by all projects (.NET 10, nullable, warnings = errors)
├── global.json                      # pins the .NET SDK and the test runner
├── dotnet-tools.json                # local tools (dotnet-ef)
├── src/
│   ├── FosolHat.Domain/
│   ├── FosolHat.Application/
│   ├── FosolHat.Infrastructure/
│   └── FosolHat.Api/
└── tests/
    ├── FosolHat.Domain.Tests/       # entity rule tests, folder per business area
    ├── FosolHat.Application.Tests/  # service tests with fake repositories, folder per business area
    ├── FosolHat.Infrastructure.Tests/ # outside services (SMS gateway) against fake HTTP answers
    └── FosolHat.ArchitectureTests/  # checks the layer rules (section 10)
```

## 3. Where the code for one business area lives

Everything about Catalog:

```
FosolHat.Domain/Catalog/                 Category, Product, ProductUnit: the business objects and their rules
FosolHat.Application/Catalog/
├── Dtos/                                the JSON shapes the API sends and receives
├── Interfaces/                          ICategoryRepository, IProductRepository, ICatalogUnitOfWork
└── Services/                            IProductService + ProductService: the steps of each feature (use case)
FosolHat.Infrastructure/Catalog/         CatalogDbContext, repository implementations, table configurations, Migrations/
FosolHat.Api/Controllers/Catalog/        HTTP: receive the request, call a service, return the response
docs/modules/catalog.md                  what this area does: read it first
```

New classes are registered in one place per layer: `FosolHat.Application/DependencyInjection.cs` (services) and `FosolHat.Infrastructure/DependencyInjection.cs` (DbContext, unit of work, repositories, outside services). Both are called from `Program.cs`.

A restaurant comparison:

| Layer | Role | Never does |
|---|---|---|
| Api (controllers) | **Waiter**: takes the order, brings the result | Cooking (business logic), going to the storeroom (database) |
| Application (services) | **Manager**: decides the steps for each request | Talks to the database directly; asks the storekeeper |
| Infrastructure (repositories) | **Storekeeper**: fetches and stores things | Business decisions |
| Domain (entities) | **The rulebook**: "an order can't change after cut-off" | Knows nothing about the web or the database |

**Interfaces (SOLID).** Controllers know only `IProductService`, services know only `IProductRepository` and `ICatalogUnitOfWork`, and only Infrastructure knows EF Core. That's why a service can be tested with fake repositories (no database), and why the database code can change without touching services.

**Unit of work.** Repositories load and add objects, but don't save. At the end of a use case, the service calls `_unitOfWork.SaveChangesAsync()` once, so all changes are written together in one transaction. The area's DbContext *is* the unit of work.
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
4. **Repository**: add the query method to the interface (`Application/<Area>/Interfaces/`) and implement it (`Infrastructure/<Area>/`).
5. **Service**: add the method to the interface and the class: load → entity method → save → DTO.
6. **Service test** with fake repositories (NSubstitute).
7. **Controller action**: one service call, plus `ProducesResponseType` and `///` comments (they appear in Scalar).
8. **Register** new classes in `DependencyInjection.cs` (services in Application, repositories in Infrastructure).
9. **Migration** if tables changed (section 8).
10. **Update the area's page in `docs/modules/`**: new endpoints, rules, error codes or tables.
11. **Regenerate the API client** if endpoints or DTOs changed: with the API running, `npm run api-client:update` in the repo root, then commit `packages/api-client/openapi.json` and `src/schema.ts` (see [packages/api-client](../../packages/api-client/README.md)).

**Git:** every feature has its own branch (`feature/<name>`), and changes go into `main` through a pull request. See [CLAUDE.md](../../CLAUDE.md).

**Switches and limits admins may want to change** (a feature on/off, "max 5 attempts", "wait 60 seconds"): make them **runtime settings** instead of constants. Declare them in your business area, register them, and read them with `IAppSettings`; they then appear in `/admin/settings`. How-to: [Settings README](../modules/settings.md#adding-a-setting-to-your-module). Secrets and connection strings stay in `appsettings.json`.

## 6. Errors and error codes

Services and entities **throw** these exceptions (`BusinessRuleException` from `FosolHat.Domain.Common`, the others from `FosolHat.Application.Common`). `AppExceptionHandler` in `FosolHat.Api` turns them into JSON responses:

| Exception | HTTP | When |
|---|---|---|
| `BadRequestException` | 400 | The input is wrong in a way the DTO attributes couldn't check |
| `UnauthorizedException` | 401 | Login failed or a token is invalid (wrong code, expired refresh token) |
| `ForbiddenException` | 403 | The user is known but may not do this (blocked account, not their record) |
| `NotFoundException` | 404 | The record doesn't exist |
| `BusinessRuleException` | 409 | The request is valid, but a business rule forbids it (cut-off passed, name taken) |
| `TooManyRequestsException` | 429 | Asked too often (a new SMS code within a minute) |
| `ServiceUnavailableException` | 503 | An outside service isn't working right now (the SMS gateway refused a login code) |
| `DbUpdateConcurrencyException` (EF Core) | 409 `request.conflict` | Two requests changed the same versioned row at the same moment; the second one loses and can retry |
| `DbUpdateException` from a unique index (PostgreSQL `23505`) | 409 `request.conflict` | Two requests added the same thing at the same moment (both checked "does it exist?" first); the unique index stops the second one, which can retry |
| *(invalid request body)* | 400 | Automatic, from the validation attributes on request DTOs |
| *(no token / wrong role)* | 401 / 403 | Automatic, from `[Authorize]` (see below) |
| *(anything else)* | 500 | A bug; the details are in the server log |

Response body (standard "problem details" format):

```json
{ "status": 409, "title": "category.name_taken", "detail": "A category named 'Vegetables' already exists." }
```

- **`title` is the error code**: lower_snake_case, `<entity>.<reason>`. It never changes, so the frontend uses it to show a Bangla or English message.
- `detail` is for developers and logs.

Each business area's page in docs/modules/ lists its error codes.

### Login and permissions

Apps send `Authorization: Bearer <access token>` (from `/auth/login`). The API checks the token on every request; it is set up in `FosolHat.Api/Common/AuthenticationSetup.cs`. Besides the signature and expiry it checks that the user is still active and still has the role in the token, so blocking someone or changing their role works at once (401 otherwise).

**Protect a controller** with a role from `FosolHat.Application.Common.Roles` (never type the role as a string):

```csharp
[ApiController]
[Route("admin/products")]
[Authorize(Roles = Roles.OpsOrAdmin)]     // or Roles.Admin, Roles.HubAgent, ...; [Authorize] = any logged-in user
public class AdminProductsController : ControllerBase
```

**Check ownership in the service**, not the controller. A role says what *kind* of user is calling; it doesn't say the order belongs to them. Inject `ICurrentUser` (`FosolHat.Application.Common`):

```csharp
public OrderService(IOrderRepository orderRepository, ICurrentUser currentUser, ...)

if (order.BuyerId != _currentUser.UserId)
{
    throw new ForbiddenException("order.not_yours", "This order belongs to another buyer.");
}
```

Services never use `HttpContext`. `ICurrentUser` is implemented in the Api project, so in tests you replace it with `Substitute.For<ICurrentUser>()`.

**Login rate limit and the reverse proxy.** The `/auth` endpoints allow 20 requests a minute per IP address (`AuthenticationSetup.AddLoginRateLimit`). On a server the API sits behind a reverse proxy, so every request arrives from the proxy's address. Set **`ReverseProxy:TrustedNetworks`** to the network the proxy sends from (for Docker Compose usually `["172.16.0.0/12"]`); the API then takes the visitor's address from the proxy's `X-Forwarded-For` header (`Common/ReverseProxySetup.cs`, first in the pipeline). Only those networks are trusted, and only the last address the proxy added counts, so a visitor can't pretend to be someone else by sending the header themselves. Left empty outside Development, the API logs a warning at start-up, because all users would share one limit.

## 7. Logging

We use **Serilog**. It's set up once in `FosolHat.Api` (`Program.cs` and the `"Serilog"` section of `appsettings.json`). Services just use the normal .NET `ILogger<T>`, and Serilog writes what they log.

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

- **One PostgreSQL database, one schema per business area** (`catalog.products`, `ordering.orders`). Table and column names are `snake_case`, automatically.
- **Each business area has its own DbContext and its own migrations**, in `FosolHat.Infrastructure/<Area>/Migrations/`.
- **IDs** are GUIDs created in C# (`Entity` base class), not by the database.

**Changing tables:**

```powershell
# from backend/
dotnet ef migrations add <WhatChanged> `
  --project src/FosolHat.Infrastructure `
  --startup-project src/FosolHat.Api `
  --context <Area>DbContext `
  --output-dir <Area>/Migrations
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
| Entity tests | `tests/FosolHat.Domain.Tests/<Area>` | No | "Skip after cut-off is not allowed" |
| Service tests | `tests/FosolHat.Application.Tests/<Area>` | No (fake repositories with NSubstitute) | "Create with a taken name returns category.name_taken" |
| Gateway tests | `tests/FosolHat.Infrastructure.Tests` | No (a fake `HttpMessageHandler` answers) | "BulkSMSBD code 1007 throws with 'balance insufficient'" |

Test names are sentences (`Deactivate_marks_the_product_inactive_and_saves`). A failing test should tell you what broke without opening it.

## 10. Rules the build checks for you

`FosolHat.ArchitectureTests` fail the build if someone breaks the structure:

| Test | Rule |
|---|---|
| `Domain_references_no_other_project` / `Domain_does_not_use_the_database_or_the_web` | Entities are plain C# |
| `Application_references_only_the_domain` / `Application_does_not_use_the_database_or_the_web` | Services use interfaces, never EF Core |
| `Infrastructure_references_only_application_and_domain` | Infrastructure never uses the Api |
| `Controllers_do_not_use_infrastructure_or_the_database` | Controllers use services only (no repositories, no EF Core) |
| `A_business_area_does_not_use_another_business_area` | e.g. `Application/Catalog` never uses `Application/Identity` |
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
| API won't start: `Identity:Jwt:SigningKey must be at least 32 characters` or `No SMS gateway is configured` | You're not running in Development (use `--launch-profile http`). Other environments need a real signing key (`Identity__Jwt__SigningKey`) and an SMS gateway (`Sms__Provider=BulkSmsBd`, `Sms__BulkSmsBd__ApiKey`, `Sms__BulkSmsBd__SenderId`). |
| 401 on every endpoint in Scalar | No token, or it expired after 15 minutes. Log in again (section 1) and paste the new `accessToken`. |
| 403 on admin endpoints | Your user's role isn't allowed. Log in as `01700000000` (Admin in Development), or have an admin change your role. |
| 429 on `/auth/...` | Wait a minute: there's a 60-second wait between codes per number and a limit of 20 auth requests per minute per IP. |
| An NU1202 error when adding an EF package | You picked an 11.x version, which needs .NET 11. Use the **10.x** versions. |
| A 500 error when sending a request with validation attributes | Don't write `[property: Range(...)]` on record parameters; write `[Range(...)]`. |
| A request failed with 500 and you need to know why | Open today's file in `src/FosolHat.Api/logs/errors/`. The stack trace is there. Copy the trace id and search the main log for it to see the whole request. |
| Bangla text looks like `à¦Ÿà¦®` in PowerShell | Usually just the console's display encoding, not the data. Check in Scalar or the browser. |

## 13. Business area documentation

Every business area has a page in `docs/modules/`, linked in the table in section 2. Read it before changing that area, and update it in the same pull request when you change endpoints, rules, error codes or tables.
