# Supply module

## What it does

**Where the food comes from.** Village **hubs** are collection points: farmers nearby bring their harvest there, where it is weighed, graded and packed. **Hub agents** (users with the HubAgent role) work at one hub each and look after its **farmers**. Farmers don't log in: agents and ops keep their records, and farmers get SMS only.

Built so far: **hubs, hub agents and farmers**, with admin pages for ops and field endpoints for agents. Weekly allocations (how much each farmer supplies) and harvest logs come next. See "What's next".

## Entities and rules

### Hub (`Domain/Supply/Hub.cs`) and HubAgent (`HubAgent.cs`)

| Field | Meaning |
|---|---|
| `Name` | E.g. "Savar hub". 2–100 characters, **unique** (case-insensitive: `hub.name_taken`) |
| `Area` | Village, upazila and district. 2–200 characters |
| `IsActive` | False when the hub is closed: no new farmers can be registered there or moved there (`hub.inactive`). Hubs are never deleted |
| `Agents` | `HubAgent`: `UserId` (an Identity user) and `AddedAt` |
| `CreatedAt`, `UpdatedAt` | UTC |

Rules for agents (`HubService.AddAgentAsync`, `Hub.AddAgent`, `RemoveAgent`):

- Ops add an agent **by phone number**. The person must have an account (`hub.agent_not_found`, 404): they log in once, then an admin gives them the **Hub agent** role on the Users page. An account with another role, or a deactivated one, is refused (`hub.agent_not_hub_agent`).
- **An agent works at one hub** (unique `user_id` in `hub_agents`; `hub.agent_in_other_hub`). That way the field app always knows which hub's farmers to show.
- Adding the same agent twice: `hub.already_agent`. Removing someone who isn't there: `hub.not_agent`. Removing an agent keeps their account.
- Users are read through `IUserLookup` (in `Application/Common`), which Identity implements in `Infrastructure/Identity/UserLookup.cs`.

### Farmer (`Domain/Supply/Farmer.cs`)

| Field | Meaning |
|---|---|
| `HubId` | The hub the farmer brings the harvest to |
| `Name`, `Village` | 2–150 characters each |
| `PhoneNumber` | For SMS. Normalized like users' numbers (`+8801XXXXXXXXX`, `Domain/Common/PhoneNumber.cs`). **Unique** (`farmer.phone_taken`), so an SMS always reaches the right person |
| `BkashNumber` | For payouts, normalized; null = paid in cash |
| `IsActive` | False when the farmer no longer supplies us. Farmers are never deleted: harvests and payouts will point to them |
| `RegisteredByUserId` | The agent or ops user who registered them |
| `CreatedAt`, `UpdatedAt` | UTC |

Rules:

- New farmers go to an **open** hub (`hub.inactive`). Ops can move a farmer to another open hub by changing `HubId` (`Farmer.MoveToHub`); agents can't.
- Agents register and change only **their own hub's** farmers (`farmer.not_in_your_hub`, 403). An agent who isn't at a hub yet gets 403 `field.no_hub` everywhere in the field API.

## API

### Admin (`[Authorize(Roles = OpsOrAdmin)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/admin/hubs` | All hubs, ordered by name, each with its agents (phone numbers) and number of active farmers |
| GET | `/admin/hubs/{hubId}` | One hub |
| POST | `/admin/hubs` | Body `{ name, area }`. Creates an open hub (201) |
| PUT | `/admin/hubs/{hubId}` | Changes name and area |
| POST | `/admin/hubs/{hubId}/deactivate` · `/activate` | Closes or opens the hub (204) |
| POST | `/admin/hubs/{hubId}/agents` | Body `{ phoneNumber }`. Adds a hub agent. Returns the hub |
| DELETE | `/admin/hubs/{hubId}/agents/{userId}` | Removes the agent from the hub. Returns the hub |
| GET | `/admin/farmers?hubId=&search=&includeInactive=` | Farmers ordered by name (max 500). `search` matches part of the name, village or phone number (case-insensitive) |
| GET | `/admin/farmers/{farmerId}` | One farmer |
| POST | `/admin/farmers` | Body `{ hubId, name, phoneNumber, village, bkashNumber }` (`bkashNumber` null for cash). Registers a farmer (201) |
| PUT | `/admin/farmers/{farmerId}` | Same body. A different `hubId` moves the farmer |
| POST | `/admin/farmers/{farmerId}/deactivate` · `/activate` | (204) |

### Field (`[Authorize(Roles = HubAgent)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/field/hub` | The agent's hub |
| GET | `/field/farmers?search=` | The hub's farmers, active and not, ordered by name |
| POST | `/field/farmers` | Body `{ name, phoneNumber, village, bkashNumber }`. Registers a farmer at the agent's hub (201) |
| PUT | `/field/farmers/{farmerId}` | Same body. Only the hub's own farmers |

## Error codes

| Code (`title` in the response) | HTTP | Meaning |
|---|---|---|
| `hub.not_found` | 404 | No hub with this id |
| `hub.name_taken` | 409 | Another hub has this name |
| `hub.inactive` | 409 | The hub is closed: no new farmers there |
| `hub.agent_not_found` | 404 | No account has this phone number |
| `hub.agent_not_hub_agent` | 409 | The account doesn't have the HubAgent role, or is deactivated |
| `hub.agent_in_other_hub` | 409 | The agent already works at another hub |
| `hub.already_agent` / `hub.not_agent` | 409 | Adding an agent twice / removing someone who isn't there |
| `farmer.not_found` | 404 | No farmer with this id |
| `farmer.phone_taken` | 409 | Another farmer has this phone number |
| `farmer.not_in_your_hub` | 403 | An agent tried to change another hub's farmer |
| `field.no_hub` | 403 | The agent hasn't been added to a hub yet |
| *(validation)* | 400 | A field missing or too long, or a number that isn't a Bangladeshi mobile number |
| *(no body)* | 401 / 403 | No valid access token / wrong role |

## Database

Schema **`supply`**. Migrations are in `FosolHat.Infrastructure/Supply/Migrations/` (`InitialSupply`), and the history table is `supply.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `supply.hubs` | `id`, `name`, `area`, `is_active`, `created_at`, `updated_at` | PK `id`; **unique** `name` |
| `supply.hub_agents` | `id`, `hub_id`, `user_id`, `added_at` | PK `id`; FK `hub_id → hubs.id` (cascade); **unique** `user_id` (one hub per agent); no FK to users (Identity's schema) |
| `supply.farmers` | `id`, `hub_id`, `name`, `phone_number`, `village`, `bkash_number` (nullable), `is_active`, `registered_by_user_id`, `created_at`, `updated_at` | PK `id`; FK `hub_id → hubs.id` (restrict); **unique** `phone_number` |

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Supply/Hub.cs`, `HubAgent.cs`, `Farmer.cs` | The business objects and their rules |
| `FosolHat.Application/Supply/Dtos/HubDtos.cs`, `FarmerDtos.cs` | Request and response shapes |
| `FosolHat.Application/Supply/Interfaces/IHubRepository.cs`, `IFarmerRepository.cs`, `ISupplyUnitOfWork.cs` | Interfaces the services use |
| `FosolHat.Application/Supply/Services/IHubService.cs`, `HubService.cs` | Ops: hubs and their agents |
| `FosolHat.Application/Supply/Services/IFarmerService.cs`, `FarmerService.cs` | Ops: farmers of every hub |
| `FosolHat.Application/Supply/Services/IFieldService.cs`, `FieldService.cs` | Hub agents: their hub and its farmers |
| `FosolHat.Application/Common/IUserLookup.cs` | How Supply reads users (implemented by Identity) |
| `FosolHat.Infrastructure/Supply/SupplyDbContext.cs` | EF Core context for schema `supply`; also the unit of work |
| `FosolHat.Infrastructure/Supply/HubRepository.cs`, `FarmerRepository.cs`, `*Configuration.cs` | Queries and tables |
| `FosolHat.Api/Controllers/Supply/AdminHubsController.cs`, `AdminFarmersController.cs`, `FieldController.cs` | The endpoints above |

Registration: services in `FosolHat.Application/DependencyInjection.cs`; DbContext, unit of work and repositories in `FosolHat.Infrastructure/DependencyInjection.cs`.

Tests: `backend/tests/FosolHat.Domain.Tests/Supply/` (`HubTests`, `FarmerTests`) and `backend/tests/FosolHat.Application.Tests/Supply/` (`HubServiceTests`, `FarmerServiceTests`, `FieldServiceTests`).

Frontend: admin app `apps/admin/src/pages/hubs/` and `pages/farmers/`. The field app for agents (mobile web inside the admin app) comes with allocations and harvest logs.

## What's next

- **Allocations:** for each cycle, how much of each product each farmer supplies, at the price list's farmer price, starting from the week's demand (Ordering's demand per product). Farmers get an SMS (`NotifyFarmers`, needs Notifications).
- **Harvest logs:** weight and grade (`A`, `B`, `Reject`) per allocation, logged by the agent on harvest day. **Append-only**: corrections are new rows. Photo and crate QR later (uploads, Fulfillment).
- **Field app** pages for agents: their farmers, this week's allocations, harvest logging.
- **Farmer crops** (what each farmer grows), to suggest allocations.
- Shortfall or surplus adjusting order lines (events to Ordering and Fulfillment), and accepted harvest becoming farmer payable (Money).

More detail: [docs/architecture.md](../architecture.md), sections 4.4, 5 and 6.
