# Supply module

## What it does

**Where the food comes from.** Village **hubs** are collection points: farmers nearby bring their harvest there, where it is weighed, graded and packed. **Hub agents** (users with the HubAgent role) work at one hub each and look after its **farmers**. Farmers don't log in: agents and ops keep their records, and farmers get SMS only.

Built so far:

- **Hubs, hub agents and farmers**, with admin pages for ops. **Farmer crops**: what each farmer grows and how much they usually bring a week.
- **Allocations**: for each cycle (week), how much of each product each farmer is asked to bring, at the price list's farmer price. Ops plan them next to the week's demand, helped by **suggestions** from the farmers' crops.
- **Harvest logs**: on harvest day the agent weighs each delivery and records it as grade `A`, `B` or `Reject`. What the farmer earns follows from these logs. The agent can add a **photo** of the weighed produce to each weighing.
- The **field app** for agents (phone-sized pages in the admin app): this week's allocations with weighing (also **without a connection**), and the hub's farmers.

See "What's next" for what is still missing.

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
| `Crops` | `FarmerCrop` rows (`FarmerCrop.cs`): `ProductId` with the product's names and unit copied from Catalog, `WeeklyQuantity` (what the farmer can usually bring in a week, or null when not known), `AddedAt`, `UpdatedAt` |

Rules:

- **Crops:** one per product (`Farmer.SetCrop` adds it, or changes the weekly quantity if the farmer already grows it); at most 30 (`farmer.too_many_crops`). The weekly quantity follows the allocation quantity rules (`farmer_crop.invalid_quantity`, `farmer_crop.whole_units_only`). Only active products (`product.not_found`, read through `ICatalogLookup`). Removing a crop the farmer doesn't grow: `farmer_crop.not_found`. Agents change only their hub's farmers' crops. A farmer is always loaded with their crops.
- New farmers go to an **open** hub (`hub.inactive`). Ops can move a farmer to another open hub by changing `HubId` (`Farmer.MoveToHub`); agents can't.
- Agents register and change only **their own hub's** farmers (`farmer.not_in_your_hub`, 403). An agent who isn't at a hub yet gets 403 `field.no_hub` everywhere in the field API.

### Allocation (`Domain/Supply/Allocation.cs`) and HarvestLog (`HarvestLog.cs`)

| Field | Meaning |
|---|---|
| `CycleId` | The cycle (week) |
| `FarmerId`, `HubId` | The farmer, and the hub they belonged to when it was planned (the harvest is weighed there) |
| `ProductId`, `ProductNameBn`, `ProductNameEn`, `Unit` | Copied from the catalog when planned |
| `Quantity` | Units the farmer is asked to supply: more than 0, at most 100 000, at most 3 decimals; whole numbers for `Piece` and `Dozen` |
| `FarmerPrice`, `GradeAPremiumPercent` | **Copied** from the cycle's published price list when planned, so later price list edits don't change what was promised |
| `CreatedByUserId`, `CreatedAt`, `UpdatedAt` | Who planned it, and when (UTC) |
| `HarvestLogs` | Every weighing, oldest first |

A `HarvestLog` has `Quantity` (same rules as above), `Grade` (`A`, `B` or `Reject`), an optional `Note` (max 300), `ReplacesHarvestLogId`, `LoggedByUserId`, `LoggedAt` and `PhotoFileName` (null until a photo is added).

Rules:

- **One allocation per farmer, product and cycle** (`allocation.already_exists`): change the quantity instead.
- Only active farmers at an open hub (`farmer.inactive`, `hub.inactive`), and only products on the cycle's **published** price list (`allocation.not_priced`). The farmer price is taken from the Dhaka list, or from the HubLocal list if the product is only there. Prices are read through `ICatalogLookup` (`Application/Common`).
- The quantity can be changed at any time. An allocation can be **deleted only before any weighing** (`allocation.has_harvest`).
- **Harvest logs are append-only.** A wrong weighing is corrected by sending a new log with `replacesHarvestLogId`; the old one stays, marked as replaced (`harvest_log.not_found` if it belongs to another allocation, `harvest_log.already_replaced` if it was already corrected). Only logs that aren't replaced count.
- The **client chooses the log's id** (a new GUID). Sending the same id again does nothing, so a retry after a lost connection doesn't record the weighing twice. An id already used by another allocation: `harvest_log.id_taken`.
- **What the farmer earns** (`FarmerAmount`): grade A at `FarmerPrice × (1 + GradeAPremiumPercent / 100)`, grade B at `FarmerPrice`, Reject nothing; each rounded to 2 decimals. Harvesting more or less than planned is allowed.
- Agents see and weigh only **their hub's** allocations (`allocation.not_in_your_hub`, 403).
- **Suggestions** (`AllocationService.SuggestAsync`, nothing is saved): for each product buyers ordered more of than is planned (demand from `IOrderLookup.GetDemandAsync`: every order that isn't cancelled, drafts too; planned: every hub's allocations), the active farmers at open hubs who grow it and have no allocation for it yet. The biggest weekly quantity goes first; each farmer is asked for their weekly quantity, or less when that covers the shortfall, until it is covered. Farmers without a known weekly quantity come last and are asked for the rest. Pieces and dozens are rounded up to whole numbers. With `hubId`, only that hub's farmers are suggested (the shortfall is still the whole week's).
- **Harvest photos:** after a weighing, the agent can add a photo of the produce (JPEG, PNG or WebP, at most 5 MB, checked by the file's first bytes and saved as a clean copy without metadata such as GPS, see [Catalog](catalog.md): `harvest_log.photo_invalid`, `harvest_log.photo_too_large`). A new photo replaces the old one, whose file is deleted. The photo is the only thing that changes on a log after it is written. Only a weighing of this allocation that still counts can get a photo (`harvest_log.not_found`, `harvest_log.already_replaced`); the photo of a corrected weighing stays readable. The rules are checked before the file is written, so a refused upload leaves nothing on disk.
- **Photos are private:** they are kept outside the public files (`HarvestPhotos:Folder` in appsettings, default `private-uploads/harvests`) and served only through the API, to the hub's agents and to ops.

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
| GET | `/admin/farmers/crop-products` | Products that can be chosen as crops (every active product, by English name) |
| PUT | `/admin/farmers/{farmerId}/crops/{productId}` | Body `{ weeklyQuantity }` (null = not known). Adds the crop or changes it. Returns the farmer |
| DELETE | `/admin/farmers/{farmerId}/crops/{productId}` | Removes the crop. Returns the farmer |
| GET | `/admin/allocations?cycleId=&hubId=` | A cycle's allocations (optionally one hub's), with the harvest so far, ordered by product (English name) |
| GET | `/admin/allocations/suggestions?cycleId=&hubId=` | Products short of supply (ordered, planned, shortfall) with suggested farmers and quantities (see the rules above) |
| POST | `/admin/allocations` | Body `{ cycleId, farmerId, productId, quantity }`. Plans an allocation (201) |
| PUT | `/admin/allocations/{allocationId}` | Body `{ quantity }`. Changes the quantity |
| DELETE | `/admin/allocations/{allocationId}` | Deletes an allocation without weighings (204) |
| GET | `/admin/allocations/{allocationId}/harvest-logs/{harvestLogId}/photo` | The photo of a weighing (image file) |

### Field (`[Authorize(Roles = HubAgent)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/field/hub` | The agent's hub |
| GET | `/field/farmers?search=` | The hub's farmers, active and not, ordered by name |
| POST | `/field/farmers` | Body `{ name, phoneNumber, village, bkashNumber }`. Registers a farmer at the agent's hub (201) |
| PUT | `/field/farmers/{farmerId}` | Same body. Only the hub's own farmers |
| GET | `/field/farmers/crop-products` | Products that can be chosen as crops |
| PUT · DELETE | `/field/farmers/{farmerId}/crops/{productId}` | Same as the admin endpoints, for the hub's own farmers |
| GET | `/field/allocations?cycleId=` | The hub's allocations for a cycle, with the harvest so far. Without `cycleId`: the week of the hub's most recently planned allocation (empty list if none) |
| POST | `/field/allocations/{allocationId}/harvest-logs` | Body `{ id, quantity, grade, replacesHarvestLogId, note }`. Records a weighing (or a correction). Returns the allocation |
| POST | `/field/allocations/{allocationId}/harvest-logs/{harvestLogId}/photo` | multipart/form-data with the image in a field named `photo`. Adds or replaces the weighing's photo. Returns the allocation (each log has `hasPhoto`) |
| GET | `/field/allocations/{allocationId}/harvest-logs/{harvestLogId}/photo` | The photo of a weighing at the agent's hub (image file) |

Example: weighing 12.5 kg of grade A, then correcting it to 12 kg:

```json
POST /field/allocations/01a2.../harvest-logs
{ "id": "6f1c...", "quantity": 12.5, "grade": "A", "replacesHarvestLogId": null, "note": null }

POST /field/allocations/01a2.../harvest-logs
{ "id": "9b40...", "quantity": 12, "grade": "A", "replacesHarvestLogId": "6f1c...", "note": "scale was off" }
```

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
| `farmer.inactive` | 409 | Planning for a farmer who no longer supplies us |
| `cycle.not_found` | 404 | Planning for a cycle that doesn't exist |
| `allocation.not_found` | 404 | No allocation with this id |
| `allocation.already_exists` | 409 | The farmer already supplies this product this cycle |
| `allocation.not_priced` | 409 | The product isn't on the cycle's published price list |
| `allocation.invalid_quantity` / `allocation.whole_units_only` | 409 | Quantity out of range or with too many decimals / not whole for pieces and dozens |
| `allocation.has_harvest` | 409 | Deleting an allocation that already has weighings |
| `allocation.not_in_your_hub` | 403 | An agent tried to weigh another hub's allocation |
| `harvest_log.id_required` | 400 | The log's `id` is missing (empty GUID) |
| `harvest_log.id_taken` | 409 | The log id is used by another allocation |
| `harvest_log.invalid_quantity` / `harvest_log.whole_units_only` | 409 | Same quantity rules for a weighing |
| `harvest_log.not_found` | 409 | The log to correct isn't part of this allocation |
| `harvest_log.already_replaced` | 409 | The log to correct (or to add a photo to) was already corrected |
| `harvest_log.photo_invalid` | 400 | The file isn't a JPEG, PNG or WebP image |
| `harvest_log.photo_too_large` | 400 | The photo is larger than 5 MB |
| `harvest_log.no_photo` | 404 | The weighing has no photo (or its file is gone) |
| `product.not_found` | 404 | The crop's product doesn't exist or is inactive |
| `farmer.too_many_crops` | 409 | The farmer already has 30 crops |
| `farmer_crop.invalid_quantity` / `farmer_crop.whole_units_only` | 409 | Same quantity rules for a crop's weekly quantity |
| `farmer_crop.not_found` | 409 | Removing a crop the farmer doesn't grow |
| *(validation)* | 400 | A field missing or too long, or a number that isn't a Bangladeshi mobile number |
| *(no body)* | 401 / 403 | No valid access token / wrong role |

## Database

Schema **`supply`**. Migrations are in `FosolHat.Infrastructure/Supply/Migrations/` (`InitialSupply`, `AddAllocationsAndHarvestLogs`, `AddHarvestPhotos`, `AddFarmerCrops`), and the history table is `supply.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `supply.hubs` | `id`, `name`, `area`, `is_active`, `created_at`, `updated_at` | PK `id`; **unique** `name` |
| `supply.hub_agents` | `id`, `hub_id`, `user_id`, `added_at` | PK `id`; FK `hub_id → hubs.id` (cascade); **unique** `user_id` (one hub per agent); no FK to users (Identity's schema) |
| `supply.farmers` | `id`, `hub_id`, `name`, `phone_number`, `village`, `bkash_number` (nullable), `is_active`, `registered_by_user_id`, `created_at`, `updated_at` | PK `id`; FK `hub_id → hubs.id` (restrict); **unique** `phone_number` |
| `supply.farmer_crops` | `id`, `farmer_id`, `product_id`, `product_name_bn`, `product_name_en`, `unit`, `weekly_quantity` (12,3, nullable), `added_at`, `updated_at` | PK `id`; FK `farmer_id → farmers.id` (cascade); **unique** (`farmer_id`, `product_id`); index `product_id`; no FK to products (Catalog's schema) |
| `supply.allocations` | `id`, `cycle_id`, `hub_id`, `farmer_id`, `product_id`, `product_name_bn`, `product_name_en`, `unit`, `quantity` (12,3), `farmer_price` (12,2), `grade_a_premium_percent` (5,2), `created_by_user_id`, `created_at`, `updated_at`, `xmin` (row version) | PK `id`; **unique** (`cycle_id`, `farmer_id`, `product_id`); index (`cycle_id`, `hub_id`); FKs to `farmers` and `hubs` (restrict); no FK to cycles or products (other schemas) |
| `supply.harvest_logs` | `id`, `allocation_id`, `quantity` (12,3), `grade` (text), `replaces_harvest_log_id` (nullable), `note` (nullable), `logged_by_user_id`, `logged_at`, `photo_file_name` (nullable, max 100) | PK `id` (chosen by the client); FK `allocation_id → allocations.id` (restrict) |

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Supply/Hub.cs`, `HubAgent.cs`, `Farmer.cs`, `FarmerCrop.cs`, `CropProduct.cs` | The business objects and their rules |
| `FosolHat.Domain/Supply/Allocation.cs`, `HarvestLog.cs`, `HarvestGrade.cs`, `AllocationProduct.cs` | Allocations, weighings and the earnings calculation |
| `FosolHat.Application/Supply/Dtos/HubDtos.cs`, `FarmerDtos.cs`, `AllocationDtos.cs` | Request and response shapes |
| `FosolHat.Application/Supply/Interfaces/IHubRepository.cs`, `IFarmerRepository.cs`, `IAllocationRepository.cs`, `ISupplyUnitOfWork.cs` | Interfaces the services use |
| `FosolHat.Application/Supply/Services/IHubService.cs`, `HubService.cs` | Ops: hubs and their agents |
| `FosolHat.Application/Supply/Services/IFarmerService.cs`, `FarmerService.cs` | Ops: farmers of every hub, and their crops |
| `FosolHat.Application/Supply/Services/FarmerCrops.cs` | Reads crop products from Catalog (shared by the ops and field services) |
| `FosolHat.Application/Supply/Services/IAllocationService.cs`, `AllocationService.cs` | Ops: plan, change and delete allocations |
| `FosolHat.Application/Supply/Services/AllocationDtoBuilder.cs` | Builds `AllocationDto`s with farmer, hub and cycle names (shared by both services) |
| `FosolHat.Application/Supply/Services/IFieldService.cs`, `FieldService.cs` | Hub agents: their hub, its farmers, allocations, weighings and their photos |
| `FosolHat.Application/Supply/Services/HarvestPhotos.cs`, `Interfaces/IHarvestPhotoStorage.cs` | Checking, saving and reading harvest photos (shared by the field and admin services) |
| `FosolHat.Infrastructure/Supply/LocalHarvestPhotoStorage.cs`, `HarvestPhotoSettings.cs` | Harvest photos as files in a private folder (section `HarvestPhotos`) |
| `FosolHat.Application/Common/IUserLookup.cs` | How Supply reads users (implemented by Identity) |
| `FosolHat.Application/Common/ICatalogLookup.cs`, `ICycleLookup.cs` | How Supply reads farmer prices and cycles |
| `FosolHat.Application/Common/IHubLookup.cs`, `FosolHat.Infrastructure/Supply/HubLookup.cs` | How other areas read hubs: Fulfillment chooses packing hubs and finds the agent's hub |
| `FosolHat.Application/Common/IHarvestSourceLookup.cs`, `FosolHat.Infrastructure/Supply/HarvestSourceLookup.cs` | How Fulfillment traces a delivered product back to the farmers: per product, the farmers whose harvest was accepted at a hub in a cycle (grade A and B; rejects and corrected weighings don't count), with the latest harvest photo |
| `FosolHat.Application/Common/IFarmerEarningsLookup.cs`, `FosolHat.Infrastructure/Supply/FarmerEarningsLookup.cs` | How Money reads what each farmer earned in a cycle, to build payout batches, and what was bought per product (`ListPurchasesByProductAsync`) for the cycle report |
| `FosolHat.Application/Common/IAllocationLookup.cs`, `FosolHat.Infrastructure/Supply/AllocationLookup.cs` | How Notifications reads each farmer's allocations, for the weekly SMS ("SMS farmers" on the Allocations page) |
| `FosolHat.Infrastructure/Supply/SupplyDbContext.cs` | EF Core context for schema `supply`; also the unit of work |
| `FosolHat.Infrastructure/Supply/HubRepository.cs`, `FarmerRepository.cs`, `AllocationRepository.cs`, `*Configuration.cs` | Queries and tables |
| `FosolHat.Api/Controllers/Supply/AdminHubsController.cs`, `AdminFarmersController.cs`, `AdminAllocationsController.cs`, `FieldController.cs` | The endpoints above |

Registration: services in `FosolHat.Application/DependencyInjection.cs`; DbContext, unit of work and repositories in `FosolHat.Infrastructure/DependencyInjection.cs`.

Tests: `backend/tests/FosolHat.Domain.Tests/Supply/` (`HubTests`, `FarmerTests`, `AllocationTests`) and `backend/tests/FosolHat.Application.Tests/Supply/` (`HubServiceTests`, `FarmerServiceTests`, `AllocationServiceTests`, `FieldServiceTests`).

Frontend (admin app, `apps/admin/src/`):

- `pages/hubs/`, `pages/farmers/`: ops manage hubs, agents and farmers (with a Crops column and button). `common/FarmerCropsModal.tsx` adds, changes and removes crops, for ops and in the field app's Farmers tab.
- `pages/allocations/`: pick a cycle (and hub); "Ordered vs planned" per product (Ordering's demand next to allocations and harvest), the allocations table (open a row to see its weighings and their photos), the "Plan allocation" form, and "Suggest from crops" (`SuggestionsModal`: tick farmers, change quantities, plan them in one go).
- `field/`: the **field app** at `/field`, for users with the HubAgent role (the login page sends them there). Harvest tab: one card per farmer with their products, a "Weigh" form (quantity, grade, note), and on each weighing "Photo" (camera on a phone, `HarvestPhotoButton`), "View" and "Correct". `common/HarvestPhotoModal.tsx` shows a photo for both the field app and ops.
- **Offline weighing** (`field/weighingQueue.ts`, `PendingWeighings.tsx`): when the phone has no network, or the request can't reach the server, the weighing is kept in the browser's localStorage (one list per user) and shown as "Not sent yet". It is sent by itself when the connection is back (and every 30 seconds while something waits), or with "Send now". Because the id was chosen on the phone, a weighing that did reach the server before the connection dropped isn't recorded twice. A weighing the API refuses (for example, the allocation was deleted) is shown with the reason until the agent discards it. The page itself must stay open: reloading it needs a connection (there is no service worker). Photos need a connection. Farmers tab: search, register, edit.

## What's next

- Shortfall or surplus adjusting order lines (events to Ordering and Fulfillment). Farmer earnings are already paid through Money's payout batches.

More detail: [docs/architecture.md](../architecture.md), sections 4.4, 5 and 6.
