# Ordering module

## What it does

What each buyer gets each week. Orders belong to the buyer's **organization** (business or household, see [Identity](identity.md)): every member sees and changes the same weekly order. A member picks products and quantities for the open cycle (week), from that cycle's **published price list for the organization's market** (Dhaka or HubLocal). They can change or cancel the order until the cycle's cut-off. At the cut-off the order is **locked** automatically and becomes final. Ops see every order and how much of each product was ordered.

Payment is **on delivery** for now: locking does not charge anything (Money is not built yet).

Built so far: **weekly orders**. Standing orders (a repeating template for businesses) and farm box subscriptions (households) come later. See "What's next".

## Entities and rules

### Order (`Domain/Ordering/Order.cs`)

| Field | Meaning |
|---|---|
| `CycleId` | The cycle (week). Belongs to Cycles, read through `ICycleLookup` |
| `OrganizationId` | The buyer organization that owns the order (Identity, read through `IOrganizationLookup`) |
| `CreatedByUserId` | The member who started it |
| `Market` | `Dhaka` or `HubLocal`: copied from the organization when the order is created. If ops change the organization's market mid-week, this order keeps its market, so its prices stay consistent |
| `CutoffAt` | The cycle's cut-off (UTC), copied in when the order is created |
| `Status` | `Draft`, `Locked` or `Cancelled` |
| `CreatedAt`, `UpdatedAt`, `LockedAt`, `CancelledAt` | When things happened (UTC) |
| `Lines` | The products ordered (`OrderLine`) |
| `Total` | Sum of the line totals. Computed, not stored |

Rules:

- **One order per organization and cycle** (unique index). It is created by the first `SetLine` of any member.
- **A buyer without an organization can't order** (`order.no_organization`); the website sends them to set one up first.
- `SetLine(product, quantity, now)` adds the product or replaces its quantity:
  - the quantity must be above 0 and at most 10 000, with at most 3 decimals (`order_line.invalid_quantity`);
  - products sold by the piece or dozen need a whole number (`order_line.whole_units_only`).
- `RemoveLine(productId, now)` takes a product out (the API does this for quantity 0).
- `Cancel(now)`: the buyer doesn't want anything this week. The lines are kept, so ops can see what was cancelled.
- **Setting a line on a cancelled order starts again:** the old lines are removed, the order is a `Draft` with only the new line. Without this, products the buyer had cancelled would come back without them noticing.
- **Nothing changes at or after the cut-off** (`order.cutoff_passed`), and nothing changes on a locked order (`order.locked`).
- `Lock(now)` is called by the lock job, only for a `Draft` past its cut-off. An order **with lines** becomes `Locked`. An **empty** one becomes `Cancelled`, because there is nothing to deliver.

### OrderLine (`Domain/Ordering/OrderLine.cs`)

`ProductId`, `ProductNameBn`, `ProductNameEn`, `Unit` (`"Kg"`, `"Piece"` or `"Dozen"`), `Quantity` and `UnitPrice`. `LineTotal` = quantity × unit price, rounded to 2 decimals; it is computed, not stored.

The product's names, unit and price are **copied into the line** when it is set, so an order reads the same after the catalogue changes. The price comes from the cycle's published price list, which can never change after publishing. So the price copied in is already the final price at lock.

### Which products can be ordered

`OrderService` reads the cycle's prices through `ICatalogLookup.GetPricesAsync(cycleId, market)`, with the **order's** market. This interface lives in `Application/Common` and Catalog implements it in `Infrastructure/Catalog/CatalogLookup.cs`. It returns the **active** products on the cycle's **published** price list for that market. Any other product gets `order_line.not_for_sale`.

The cycle must also still accept orders (`CycleInfo.IsAcceptingOrders`: open and before the cut-off). This also covers a cycle that ops locked early.


### The lock job

`OrderJobsBackgroundService` runs `IOrderJobService.LockDueOrdersAsync` at startup and then once a minute. It locks every `Draft` order whose `CutoffAt` has passed (empty ones are cancelled). The job is idempotent: locked orders are skipped, so a repeated or delayed run is harmless.

**Two writers:** a buyer's save that started just before the cut-off and the lock job can touch the same order. The `orders` row has a version (PostgreSQL's `xmin`), and only the first save wins:

- if the buyer loses, they get `409 request.conflict`;
- if the job loses, it logs the error and retries a minute later.

## API

### Buyer (`[Authorize(Roles = Buyer)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/orders?cycleId=` | The caller's organization's orders, newest first (max 100). With `cycleId`: that cycle's order, a list of zero or one. Empty without an organization |
| GET | `/orders/{orderId}` | One of the organization's orders, with lines |
| PUT | `/orders/cycles/{cycleId}/lines/{productId}` | Body `{ "quantity": 2.5 }`. Sets the quantity (0 = remove). Creates the order on the first call. Returns the whole order |
| POST | `/orders/{orderId}/cancel` | Cancels the order before the cut-off. Returns the order |

### Admin (`[Authorize(Roles = OpsOrAdmin)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/admin/orders?cycleId=&status=` | Orders without lines, newest first (max 500), each with the organization's name, market, line count and total |
| GET | `/admin/orders/{orderId}` | One order with lines |
| GET | `/admin/orders/demand?cycleId=` | Per product: total quantity, number of orders and amount, over draft and locked orders (cancelled ones are left out), largest amount first. This is what to buy from farmers |

The organization (whose order, its name and market) comes from `IOrganizationLookup` (in `Application/Common`), which Identity implements in `Infrastructure/Identity/OrganizationLookup.cs`.

## Error codes

| Code (`title` in the response) | HTTP | Meaning |
|---|---|---|
| `cycle.not_found` | 404 | No cycle with this id |
| `order.not_found` | 404 | No order with this id |
| `order.not_yours` | 403 | The order belongs to another organization |
| `order.no_organization` | 409 | The caller hasn't set up an organization yet |
| `order.cutoff_passed` | 409 | The cut-off has passed, or the cycle no longer accepts orders |
| `order.locked` | 409 | The order is locked; nothing can change |
| `order_line.not_for_sale` | 409 | The product isn't on this cycle's published price list for the order's market (or is inactive) |
| `order_line.invalid_quantity` | 409 | Quantity is 0 or less, above 10 000, or has more than 3 decimals |
| `order_line.whole_units_only` | 409 | A fraction of a piece or dozen |
| `order.not_draft`, `order.before_cutoff` | 409 | Only the lock job can hit these (locking twice, or too early) |
| `request.conflict` | 409 | The order changed at the same moment elsewhere (another tab, or the lock job). Reload and try again |
| *(validation)* | 400 | Quantity below 0 or above 10 000; unknown status in the admin filter |
| *(no body)* | 401 / 403 | No valid access token / wrong role (team accounts can't order; buyers can't use `/admin`) |

## Database

Schema **`ordering`**. Migrations are in `FosolHat.Infrastructure/Ordering/Migrations/` (`InitialOrdering`, `OrdersBelongToOrganizations`), and the history table is `ordering.__ef_migrations_history`. `OrdersBelongToOrganizations` deletes the orders made before organizations existed: they belonged to a user, and there was no real data yet.

| Table | Columns | Keys and indexes |
|---|---|---|
| `ordering.orders` | `id`, `cycle_id`, `organization_id`, `created_by_user_id`, `market`, `cutoff_at`, `status`, `created_at`, `updated_at`, `locked_at`, `cancelled_at` | PK `id`; **unique** (`cycle_id`, `organization_id`); index (`status`, `cutoff_at`) for the lock job; no FK to cycles, organizations or users (other areas' schemas); version = `xmin` |
| `ordering.order_lines` | `id`, `order_id`, `product_id`, `product_name_bn`, `product_name_en`, `unit`, `quantity` numeric(12,3), `unit_price` numeric(12,2) | PK `id`; FK `order_id → orders.id` (cascade); **unique** (`order_id`, `product_id`); no FK to products (Catalog's schema) |

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Ordering/Order.cs`, `OrderLine.cs`, `OrderStatus.cs`, `OrderProduct.cs` | The business objects and their rules |
| `FosolHat.Application/Ordering/Dtos/OrderDtos.cs` | Request and response shapes |
| `FosolHat.Application/Ordering/Interfaces/IOrderRepository.cs`, `IOrderingUnitOfWork.cs` | Interfaces the services use |
| `FosolHat.Application/Ordering/Services/IOrderService.cs`, `OrderService.cs` | Buyer use cases: own orders, set line, cancel; the cycle, price and ownership checks |
| `FosolHat.Application/Ordering/Services/IAdminOrderService.cs`, `AdminOrderService.cs` | Ops: order list, one order, demand per product |
| `FosolHat.Application/Ordering/Services/IOrderJobService.cs`, `OrderJobService.cs` | The lock job |
| `FosolHat.Application/Common/ICatalogLookup.cs`, `IOrganizationLookup.cs` | How Ordering reads prices and organizations (implemented by Catalog and Identity) |
| `FosolHat.Infrastructure/Ordering/OrderingDbContext.cs` | EF Core context for schema `ordering`; also the unit of work |
| `FosolHat.Infrastructure/Ordering/OrderRepository.cs`, `OrderConfiguration.cs`, `OrderLineConfiguration.cs` | Queries and tables |
| `FosolHat.Infrastructure/Ordering/OrderJobsBackgroundService.cs` | Runs the lock job every minute |
| `FosolHat.Api/Controllers/Ordering/OrdersController.cs`, `AdminOrdersController.cs` | The endpoints above |

Registration: services in `FosolHat.Application/DependencyInjection.cs`; DbContext, unit of work, repository, lookups and the background job in `FosolHat.Infrastructure/DependencyInjection.cs`.

Tests: `backend/tests/FosolHat.Domain.Tests/Ordering/OrderTests.cs` and `backend/tests/FosolHat.Application.Tests/Ordering/` (`OrderServiceTests`, `AdminOrderServiceTests`, `OrderJobServiceTests`).

Frontends:
- buyer website: `apps/web/src/app/[locale]/order/` and the "My orders" list on `/account`;
- admin app: `apps/admin/src/pages/orders/`.

## What's next

- **Standing orders** (`GET|PUT /standing-order`) and **farm box subscriptions**: templates that create each week's draft when a cycle opens.
- **Payment at lock:** publish an event so Money charges the wallet or checks credit. This needs events/outbox, which isn't built yet. Prepaid but unpaid orders go `OnHold`, then are cancelled.
- **After lock:** `Packed → OutForDelivery → Delivered → Closed (→ Invoiced)`, driven by Fulfillment.

More detail: [docs/architecture.md](../architecture.md), sections 4.3, 4.4 and 5.
