# Ordering module

## What it does

What each buyer gets each week. Orders belong to the buyer's **organization** (business or household, see [Identity](identity.md)): every member sees and changes the same weekly order. A member picks products and quantities for the open cycle (week), from that cycle's **published price list for the organization's market** (Dhaka or HubLocal). They can change or cancel the order until the cycle's cut-off. At the cut-off the order is **locked** automatically and becomes final, unless a **prepaid** buyer's wallet doesn't cover it: then it goes **on hold** until they pay, and is cancelled if they don't. Ops see every order and how much of each product was ordered.

Paying: locking doesn't charge anything. [Money](money.md) charges the wallet when the delivery is delivered. **Buyers on credit** are checked when their order grows (see "Credit check" below); **prepaid** buyers are checked at the cut-off (see "Prepaid hold" below).

Built so far: **weekly orders**, **standing orders** (an organization's usual order, filled in automatically every week) and **farm boxes** (a ready-made weekly box whose contents ops choose; subscribers get it filled in as their order).

## Entities and rules

### Order (`Domain/Ordering/Order.cs`)

| Field | Meaning |
|---|---|
| `CycleId` | The cycle (week). Belongs to Cycles, read through `ICycleLookup` |
| `OrganizationId` | The buyer organization that owns the order (Identity, read through `IOrganizationLookup`) |
| `CreatedByUserId` | The member who started it |
| `DeliverySlot` | `Morning` (6–10 am) or `Afternoon` (2–8 pm) on delivery day. Starts as the organization's default (households Afternoon, restaurants and shops Morning, see `Organization.DefaultDeliverySlotFor`); the buyer can change it until the cut-off. Copied to the delivery |
| `Market` | `Dhaka` or `HubLocal`: copied from the organization when the order is created. If ops change the organization's market mid-week, this order keeps its market, so its prices stay consistent |
| `CutoffAt` | The cycle's cut-off (UTC), copied in when the order is created |
| `FromStandingOrder` | True when the standing-order job created it (see below). Members can still change it like any order |
| `FarmBoxId` | The farm box it was filled in from, when the farm box job created it (see below); otherwise null. Shown as `fromFarmBox` |
| `Status` | `Draft`, `OnHold`, `Locked` or `Cancelled` |
| `CreatedAt`, `UpdatedAt`, `LockedAt`, `CancelledAt` | When things happened (UTC) |
| `HeldAt`, `HoldUntil` | When it was put on hold, and when it is cancelled if still unpaid (UTC); null if never held |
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
- **Credit check** (`OrderService.SetLineAsync`, only when the order's total goes **up**, and only for buyers on credit). Money's terms are read through `IBuyerCreditLookup`:
  - An **overdue invoice** stops it (`order.invoice_overdue`).
  - What they owe now + the new order total may not be more than the **credit limit** (`order.over_credit_limit`; the message says how much they can still order for).
  - What they owe counts their **undelivered orders** too: locked orders from the last 14 days whose delivery isn't finished (`UndeliveredOrders`). They aren't charged until delivery, but the money is already promised. Older locked orders without a delivery are left out, so an order ops never delivered doesn't block the buyer forever.
  - Taking things out or lowering a quantity is always allowed.
- `Lock(now)` is called by the lock job, only for a `Draft` past its cut-off. An order **with lines** becomes `Locked`. An **empty** one becomes `Cancelled`, because there is nothing to deliver.

### OrderLine (`Domain/Ordering/OrderLine.cs`)

`ProductId`, `ProductNameBn`, `ProductNameEn`, `Unit` (`"Kg"`, `"Piece"` or `"Dozen"`), `Quantity` and `UnitPrice`. `LineTotal` = quantity × unit price, rounded to 2 decimals; it is computed, not stored.

The product's names, unit and price are **copied into the line** when it is set, so an order reads the same after the catalogue changes. The price comes from the cycle's published price list, which can never change after publishing. So the price copied in is already the final price at lock.

### Which products can be ordered

`OrderService` reads the cycle's prices through `ICatalogLookup.GetPricesAsync(cycleId, market)`, with the **order's** market. This interface lives in `Application/Common` and Catalog implements it in `Infrastructure/Catalog/CatalogLookup.cs`. It returns the **active** products on the cycle's **published** price list for that market. Any other product gets `order_line.not_for_sale`.

The cycle must also still accept orders (`CycleInfo.IsAcceptingOrders`: open and before the cut-off). This also covers a cycle that ops locked early.


### StandingOrder (`Domain/Ordering/StandingOrder.cs`, `StandingOrderLine.cs`)

An organization's usual weekly order. At most one per organization (unique index).

| Field | Meaning |
|---|---|
| `OrganizationId` | The buyer organization it belongs to |
| `IsPaused` | While true, no orders are created from it (e.g. closed for a holiday) |
| `UpdatedByUserId` | The member who last changed it. Orders created from it record this member as `CreatedByUserId` |
| `CreatedAt`, `UpdatedAt` | When it was saved and last changed (UTC) |
| `Lines` | `StandingOrderLine`: `ProductId`, `ProductNameBn`, `ProductNameEn`, `Unit`, `Quantity`. **No price**: each week's order uses that week's price |

Rules:

- It is made **from an order**: `new StandingOrder(organizationId, order, …)` or `CopyLinesFrom(order, …)` copies the order's products and quantities, replacing all old lines. Any of the organization's orders can be used (this week's, or a past week's); a buyer changes the list by changing an order and saving it again.
- The order must have at least one line (`standing_order.no_lines`) and belong to the same organization (`standing_order.other_organization`; the service already answers 403 `order.not_yours` before that).
- `Pause` and `Resume`. Deleting it does not touch orders already created from it.
- Any member can save, pause, resume or delete it, like the weekly order itself.

### The standing-order job

`IOrderJobService.CreateOrdersFromStandingOrdersAsync` runs every minute, just before the lock job. For every cycle that accepts orders (`ICycleLookup.ListAcceptingOrdersAsync`: open and before the cut-off) and every standing order that isn't paused:

- if the organization **already has an order for that cycle** (any status, even cancelled), it is skipped. So the job fills in each week once and never undoes a member's change or cancel;
- otherwise a new `Draft` with `FromStandingOrder = true` is created in the organization's **current** market, with each line at that cycle's published price;
- a line is left out if the product isn't on the cycle's price list (not for sale that week, or prices not published yet) or **its unit changed** since the standing order was saved (4 kg can't become 4 pieces);
- if no line is left, no order is created. The job tries again a minute later, so an order appears as soon as the week's prices are published.

Saving or resuming a standing order mid-week fills in the current week within a minute if the organization has no order for it yet. If a member starts the week's order at the same moment the job creates it, the unique index (cycle, organization) makes the job's save fail, and the next run skips that organization.

### Farm boxes (`Domain/Ordering/FarmBox.cs`, `FarmBoxWeek.cs`, `FarmBoxItem.cs`, `FarmBoxSubscription.cs`)

A **farm box** is a ready-made weekly selection ("Family vegetable box") that buyers, mostly households, subscribe to instead of building an order themselves. Ops decide each week what goes in it.

| Entity | Fields and rules |
|---|---|
| `FarmBox` | `NameEn`, `NameBn`, `DescriptionEn`, `DescriptionBn` (optional), `ApproxPrice` (the weekly target shown to buyers, above 0: `farm_box.invalid_price`), `IsActive`. Never deleted: `Deactivate` hides it from buyers and stops its orders, `Activate` brings it back |
| `FarmBoxWeek` | The contents of one box for one cycle (unique per box and cycle). `Items`: `FarmBoxItem` with product id, names, unit and quantity (no price). `SetItems` replaces all items: at most 30 (`farm_box_week.too_many_items`), each product once (`farm_box_week.duplicate_product`), quantity above 0, up to 10 000 with at most 3 decimals (`farm_box_item.invalid_quantity`), whole numbers for pieces and dozens (`farm_box_item.whole_units_only`). `Send` sets `SentAt`: it needs at least one item (`farm_box_week.empty`), and after it nothing can change (`farm_box_week.already_sent`) |
| `FarmBoxSubscription` | Which box an organization gets: `OrganizationId` (unique), `FarmBoxId`, `IsPaused`, `UpdatedByUserId`. `ChangeBox` switches to another active box (`farm_box.inactive`); `Pause`, `Resume`; cancelling deletes it |

Rules in the services:

- **Editing contents** (`AdminFarmBoxService`): the cycle must still take orders (`farm_box_week.cycle_closed`), and every product must be on that cycle's published Dhaka **or** HubLocal price list (`farm_box.product_not_priced`). The estimate (`estimatedTotal`) uses Dhaka prices; products not on the Dhaka list have no price in it.
- **Sending** needs an active box (`farm_box.inactive`), a saved week with items (`farm_box_week.empty`) and a cycle that takes orders. Until it is sent, buyers don't see the contents and nothing is ordered.
- **A standing order or a farm box, not both.** An organization with a standing order can't subscribe (`farm_box_subscription.has_standing_order`), and one with a subscription can't start a standing order (`standing_order.has_farm_box`); changing an existing standing order's lines is still allowed. Both would fill in the same weekly order.
- Any member of the organization can subscribe, switch, pause, resume or cancel, like the weekly order.
- **Skipping a week:** the buyer empties (or cancels) that week's order before the cut-off; an empty order is cancelled at the cut-off.

### The farm box job

`IOrderJobService.CreateOrdersFromFarmBoxesAsync` runs every minute, right after the standing-order job. For every cycle that accepts orders and every **sent** week of that cycle:

- boxes that are inactive and subscriptions that are paused are skipped;
- an organization that **already has an order for that cycle** (any status) is skipped, as in the standing-order job, so the box never overwrites what a member did;
- otherwise a `Draft` with `FarmBoxId` set is created in the organization's **current** market, each line at that market's price; a product not on that market's list, or whose unit changed, is left out. If no line is left, no order is made.

So sending a box fills in every subscriber's order within a minute, and a buyer who subscribes after the box was sent gets it within a minute too.

### The lock job

`OrderJobsBackgroundService` runs the standing-order job, the farm box job, then `IOrderJobService.LockDueOrdersAsync`, then `ReleaseHeldOrdersAsync`, at startup and then once a minute. The lock job looks at every `Draft` order whose `CutoffAt` has passed: empty ones are cancelled, the others are locked, or put on hold (below). The job is idempotent: only drafts are looked at, so a repeated or delayed run is harmless.

### Prepaid hold

Money charges the wallet only when the order is delivered, so a prepaid buyer could order with an empty wallet. At the cut-off:

- **Prepaid buyer whose balance doesn't pay for this order plus their undelivered orders** (same `UndeliveredOrders` sum as the credit check) → `Hold(now, holdUntil)`: status `OnHold`, `HoldUntil` = now + `ordering.prepaid_hold_hours` (default 12). Nothing can change any more (the cut-off has passed). The buyer gets an SMS with the amount missing and the deadline ([Notifications](notifications.md)).
- **Prepaid buyer with enough money, or a buyer on credit** (checked while ordering instead) → locked as before.
- The balance and terms come from Money through `IBuyerCreditLookup`.

Then, every minute, `ReleaseHeldOrdersAsync` looks at each held order:

- the wallet now covers it and their undelivered orders (or ops moved the buyer to credit) → `Release(now)`: `Locked`, delivered as usual;
- the hold time has run out → `CancelHold(now)`: `Cancelled`, nothing is delivered;
- otherwise it keeps waiting.

Ops can also **release** a held order (e.g. the buyer will pay the driver) or **cancel** it at once from the admin app. Only an order `OnHold` can be released or cancelled this way (`order.not_on_hold`).

The whole hold can be switched off with `ordering.prepaid_hold_enabled` ([Settings](settings.md)); then every order is locked at the cut-off, paid or not. Keep the hold shorter than the time between the cut-off and packing: a held order is not in Fulfillment's list of locked orders, so deliveries generated before it is released don't include it (generate again after releasing).

What is missing is `UndeliveredOrders.GetAmountMissingAsync`: this order + undelivered orders − balance. The buyer's order page (`amountToPay` on `GET /orders/{orderId}`) and the SMS use the same sum, so adding exactly that amount releases the order.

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
| PUT | `/orders/{orderId}/delivery-slot` | Body `{ "deliverySlot": "Morning" }`. Changes the slot before the cut-off (`order.cutoff_passed`, `order.locked`). Returns the order |
| POST | `/orders/{orderId}/cancel` | Cancels the order before the cut-off. Returns the order |

**Delivery progress on the buyer's orders.** Both GETs fill `delivery` on every **locked** order that has a delivery (otherwise `null`). `OrderService` reads it through `IDeliveryLookup.ListForOrdersAsync` (Fulfillment, in `Application/Common`), in one call for the whole list:

| Field | Meaning |
|---|---|
| `progress` | `Packing`, `Packed`, `OutForDelivery` or `Delivered`. This is Ordering's own enum (`DeliveryProgress` in `Application/Common`), so Fulfillment's internal statuses can change without changing the API |
| `packedAt`, `pickedUpAt`, `deliveredAt` | When each step happened |
| `deliveredTotal`, `receiverName` | What the buyer pays for the accepted quantities, and who received it (once delivered) |
| `acceptedLines` | `productId` and `acceptedQuantity` per line (once delivered) |
| `driverPhoneNumber` | The driver's phone, read through `IUserLookup`, **only while `OutForDelivery`**, so the buyer can call when the driver is on the way and not afterwards |

The admin endpoints don't include it (`delivery` is `null`); ops see deliveries in Fulfillment.

### Standing order (buyer, `[Authorize(Roles = Buyer)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/standing-order` | The caller's organization's standing order. 404 `standing_order.none` if there is none |
| POST | `/standing-order/from-order/{orderId}` | Repeat this order every week: creates the standing order, or replaces its lines. Returns it |
| POST | `/standing-order/pause` | Pause it. Returns it |
| POST | `/standing-order/resume` | Resume it. Returns it |
| DELETE | `/standing-order` | Delete it (204). Orders already created from it stay |

### Farm boxes (buyer)

| Method | Path | What it does |
|---|---|---|
| GET | `/farm-boxes?cycleId=` | **No login needed.** The active boxes, cheapest first, each with `thisWeek`: the sent contents for that cycle with Dhaka prices, or `null` while they aren't decided. Without `cycleId`: the cycle taking orders with the earliest cut-off |
| GET | `/farm-box-subscription` | The organization's subscription (box name, approx price, `isPaused`). 404 `farm_box_subscription.none` if there is none |
| PUT | `/farm-box-subscription` | Body `{ "farmBoxId": "…" }`. Subscribes, or switches to another box. Returns the subscription |
| POST | `/farm-box-subscription/pause` | Pause: no boxes until resumed. Returns the subscription |
| POST | `/farm-box-subscription/resume` | Resume. Returns the subscription |
| DELETE | `/farm-box-subscription` | Cancel (204). Orders already created from it stay |

The four subscription endpoints need the Buyer role and an organization (`order.no_organization`).

### Farm boxes (admin, `[Authorize(Roles = OpsOrAdmin)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/admin/farm-boxes` | Every box (active and inactive), cheapest first, with the number of active (not paused) subscribers |
| POST | `/admin/farm-boxes` | Body: `nameEn`, `nameBn`, `descriptionEn`, `descriptionBn`, `approxPrice`. Creates a box (201) |
| PUT | `/admin/farm-boxes/{farmBoxId}` | Same body. Changes the box |
| POST | `/admin/farm-boxes/{farmBoxId}/deactivate`, `/activate` | Hides the box from buyers and stops its orders, or brings it back (204) |
| GET | `/admin/farm-boxes/{farmBoxId}/weeks/{cycleId}` | The contents for that cycle with the Dhaka estimate; empty if none are saved yet |
| PUT | `/admin/farm-boxes/{farmBoxId}/weeks/{cycleId}` | Body `{ "items": [{ "productId": "…", "quantity": 2 }] }`. Replaces the contents (until sent) |
| POST | `/admin/farm-boxes/{farmBoxId}/weeks/{cycleId}/send` | Sends the contents: subscribers get their orders within a minute. Returns the week |

### Admin (`[Authorize(Roles = OpsOrAdmin)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/admin/orders?cycleId=&status=` | Orders without lines, newest first (max 500), each with the organization's name, market, `fromStandingOrder`, `fromFarmBox`, line count and total |
| GET | `/admin/orders/{orderId}` | One order with lines |
| POST | `/admin/orders/{orderId}/release-hold` | Locks an order on hold without waiting for payment. Returns the order |
| POST | `/admin/orders/{orderId}/cancel-hold` | Cancels an order on hold now. Returns the order |
| GET | `/admin/orders/demand?cycleId=` | Per product: total quantity, number of orders and amount, over draft, on hold and locked orders (cancelled ones are left out), largest amount first. This is what to buy from farmers |

The organization (whose order, its name and market) comes from `IOrganizationLookup` (in `Application/Common`), which Identity implements in `Infrastructure/Identity/OrganizationLookup.cs`.

## Error codes

| Code (`title` in the response) | HTTP | Meaning |
|---|---|---|
| `cycle.not_found` | 404 | No cycle with this id |
| `order.not_found` | 404 | No order with this id |
| `order.not_yours` | 403 | The order belongs to another organization |
| `order.no_organization` | 409 | The caller hasn't set up an organization yet (orders and standing order) |
| `standing_order.none` | 404 | The organization has no standing order |
| `standing_order.no_lines` | 409 | The order to repeat has no products |
| `standing_order.other_organization` | 409 | The order to repeat belongs to another organization (normally answered as 403 `order.not_yours` first) |
| `standing_order.has_farm_box` | 409 | Starting a standing order while the organization gets a farm box |
| `farm_box.not_found` | 404 | No farm box with this id |
| `farm_box.inactive` | 409 | Subscribing or switching to, or sending, a box that is no longer offered |
| `farm_box.invalid_price` | 409 | Approximate price is 0 or less |
| `farm_box.product_not_priced` | 409 | A product in the contents isn't on the cycle's published Dhaka or HubLocal price list |
| `farm_box_week.cycle_closed` | 409 | Changing or sending contents for a cycle that no longer takes orders |
| `farm_box_week.already_sent` | 409 | Changing or sending contents that were already sent |
| `farm_box_week.empty` | 409 | Sending a box with no products |
| `farm_box_week.too_many_items` | 409 | More than 30 products |
| `farm_box_week.duplicate_product` | 409 | The same product twice |
| `farm_box_item.invalid_quantity`, `farm_box_item.whole_units_only` | 409 | Same rules as order lines |
| `farm_box_subscription.none` | 404 | The organization doesn't get a box |
| `farm_box_subscription.has_standing_order` | 409 | Subscribing while the organization has a standing order |
| `order.cutoff_passed` | 409 | The cut-off has passed, or the cycle no longer accepts orders |
| `order.not_on_hold` | 409 | Releasing or cancelling the hold of an order that isn't on hold (any more) |
| `order.locked` | 409 | The order is locked; nothing can change |
| `order.over_credit_limit` | 409 | A buyer on credit: this order would take them over their credit limit |
| `order.invoice_overdue` | 409 | A buyer on credit has an overdue invoice and tried to add to their order |
| `order_line.not_for_sale` | 409 | The product isn't on this cycle's published price list for the order's market (or is inactive) |
| `order_line.invalid_quantity` | 409 | Quantity is 0 or less, above 10 000, or has more than 3 decimals |
| `order_line.whole_units_only` | 409 | A fraction of a piece or dozen |
| `order.not_draft`, `order.before_cutoff` | 409 | Only the lock job can hit these (locking twice, or too early) |
| `request.conflict` | 409 | The order changed at the same moment elsewhere (another tab, or the lock job). Reload and try again |
| *(validation)* | 400 | Quantity below 0 or above 10 000; unknown status in the admin filter |
| *(no body)* | 401 / 403 | No valid access token / wrong role (team accounts can't order; buyers can't use `/admin`) |

## Database

Schema **`ordering`**. Migrations are in `FosolHat.Infrastructure/Ordering/Migrations/` (`InitialOrdering`, `OrdersBelongToOrganizations`, `AddStandingOrders`, `AddOrderHold`, `AddDeliverySlot`, `AddFarmBoxes`), and the history table is `ordering.__ef_migrations_history`. `OrdersBelongToOrganizations` deletes the orders made before organizations existed: they belonged to a user, and there was no real data yet.

| Table | Columns | Keys and indexes |
|---|---|---|
| `ordering.orders` | `id`, `cycle_id`, `organization_id`, `created_by_user_id`, `market`, `delivery_slot` (text; rows from before slots got `Morning`), `from_standing_order`, `farm_box_id` (nullable), `cutoff_at`, `status`, `created_at`, `updated_at`, `locked_at`, `cancelled_at`, `held_at`, `hold_until` (nullable) | PK `id`; **unique** (`cycle_id`, `organization_id`); index (`status`, `cutoff_at`) for the lock job; no FK to cycles, organizations or users (other areas' schemas); version = `xmin` |
| `ordering.order_lines` | `id`, `order_id`, `product_id`, `product_name_bn`, `product_name_en`, `unit`, `quantity` numeric(12,3), `unit_price` numeric(12,2) | PK `id`; FK `order_id → orders.id` (cascade); **unique** (`order_id`, `product_id`); no FK to products (Catalog's schema) |
| `ordering.standing_orders` | `id`, `organization_id`, `is_paused`, `updated_by_user_id`, `created_at`, `updated_at` | PK `id`; **unique** `organization_id`; no FK to organizations (Identity's schema); version = `xmin` (two members changing it at once) |
| `ordering.farm_boxes` | `id`, `name_en`, `name_bn` (100), `description_en`, `description_bn` (300, nullable), `approx_price` numeric(12,2), `is_active`, `created_at`, `updated_at` | PK `id` |
| `ordering.farm_box_weeks` | `id`, `farm_box_id`, `cycle_id`, `sent_at` (nullable), `created_at`, `updated_at` | PK `id`; FK `farm_box_id → farm_boxes.id` (restrict); **unique** (`farm_box_id`, `cycle_id`); index `cycle_id` for the job; version = `xmin` |
| `ordering.farm_box_items` | `id`, `farm_box_week_id`, `product_id`, `product_name_bn`, `product_name_en`, `unit`, `quantity` numeric(12,3) | PK `id`; FK `farm_box_week_id → farm_box_weeks.id` (cascade); **unique** (`farm_box_week_id`, `product_id`) |
| `ordering.farm_box_subscriptions` | `id`, `organization_id`, `farm_box_id`, `is_paused`, `updated_by_user_id`, `created_at`, `updated_at` | PK `id`; **unique** `organization_id`; FK `farm_box_id → farm_boxes.id` (restrict); version = `xmin` |
| `ordering.standing_order_lines` | `id`, `standing_order_id`, `product_id`, `product_name_bn`, `product_name_en`, `unit`, `quantity` numeric(12,3) | PK `id`; FK `standing_order_id → standing_orders.id` (cascade); **unique** (`standing_order_id`, `product_id`) |

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Ordering/Order.cs`, `OrderLine.cs`, `OrderStatus.cs`, `OrderProduct.cs` | The business objects and their rules |
| `FosolHat.Domain/Ordering/StandingOrder.cs`, `StandingOrderLine.cs` | The standing order and its rules |
| `FosolHat.Domain/Ordering/FarmBox.cs`, `FarmBoxWeek.cs`, `FarmBoxItem.cs`, `FarmBoxSubscription.cs` | Farm boxes, their weekly contents and subscriptions |
| `FosolHat.Application/Ordering/Dtos/OrderDtos.cs`, `StandingOrderDtos.cs`, `FarmBoxDtos.cs` | Request and response shapes |
| `FosolHat.Application/Ordering/Interfaces/IOrderRepository.cs`, `IStandingOrderRepository.cs`, `IFarmBoxRepository.cs`, `IFarmBoxWeekRepository.cs`, `IFarmBoxSubscriptionRepository.cs`, `IOrderingUnitOfWork.cs` | Interfaces the services use |
| `FosolHat.Application/Ordering/Services/IStandingOrderService.cs`, `StandingOrderService.cs` | Buyer: get, save from an order, pause, resume, delete |
| `FosolHat.Application/Ordering/Services/IFarmBoxService.cs`, `FarmBoxService.cs` | Buyer: boxes on offer, subscribe, switch, pause, resume, cancel |
| `FosolHat.Application/Ordering/Services/IAdminFarmBoxService.cs`, `AdminFarmBoxService.cs` | Ops: boxes, weekly contents, send |
| `FosolHat.Application/Ordering/Services/IOrderService.cs`, `OrderService.cs` | Buyer use cases: own orders, set line, cancel; the cycle, price and ownership checks |
| `FosolHat.Application/Ordering/Services/IAdminOrderService.cs`, `AdminOrderService.cs` | Ops: order list, one order, demand per product, release or cancel a hold |
| `FosolHat.Application/Ordering/Services/IOrderJobService.cs`, `OrderJobService.cs` | The standing-order job, the farm box job, the lock job (with the prepaid hold) and the release job |
| `FosolHat.Application/Ordering/Services/UndeliveredOrders.cs` | The total of a buyer's locked, not yet delivered orders, and what a held order still misses (credit check and prepaid hold) |
| `FosolHat.Application/Ordering/OrderingRuntimeSettings.cs` | `ordering.prepaid_hold_enabled`, `ordering.prepaid_hold_hours` |
| `FosolHat.Application/Common/ICycleLookup.cs`, `ICatalogLookup.cs`, `IOrganizationLookup.cs`, `IDeliveryLookup.cs`, `IUserLookup.cs`, `IBuyerCreditLookup.cs` | How Ordering reads cycles, prices, organizations, delivery progress, the driver's phone and the buyer's credit (implemented by Cycles, Catalog, Identity, Fulfillment and Money) |
| `FosolHat.Application/Common/IOrderLookup.cs`, `FosolHat.Infrastructure/Ordering/OrderLookup.cs` | How other areas read orders: Fulfillment lists a cycle's locked orders with their lines; Notifications lists orders put on hold, holds ending, locked orders and drafts closing soon; Supply reads the week's demand per product (`GetDemandAsync`) to suggest allocations |
| `FosolHat.Infrastructure/Ordering/OrderingDbContext.cs` | EF Core context for schema `ordering`; also the unit of work |
| `FosolHat.Infrastructure/Ordering/OrderRepository.cs`, `OrderConfiguration.cs`, `OrderLineConfiguration.cs` | Queries and tables for orders |
| `FosolHat.Infrastructure/Ordering/StandingOrderRepository.cs`, `StandingOrderConfiguration.cs`, `StandingOrderLineConfiguration.cs` | Queries and tables for standing orders |
| `FosolHat.Infrastructure/Ordering/FarmBoxRepository.cs`, `FarmBoxWeekRepository.cs`, `FarmBoxSubscriptionRepository.cs` and their `…Configuration.cs` files | Queries and tables for farm boxes |
| `FosolHat.Infrastructure/Ordering/OrderJobsBackgroundService.cs` | Runs the jobs every minute |
| `FosolHat.Api/Controllers/Ordering/OrdersController.cs`, `StandingOrderController.cs`, `AdminOrdersController.cs`, `FarmBoxesController.cs`, `AdminFarmBoxesController.cs` | The endpoints above |

Registration: services in `FosolHat.Application/DependencyInjection.cs`; DbContext, unit of work, repository, lookups and the background job in `FosolHat.Infrastructure/DependencyInjection.cs`.

Tests: `backend/tests/FosolHat.Domain.Tests/Ordering/` (`OrderTests`, `StandingOrderTests`, `FarmBoxTests`) and `backend/tests/FosolHat.Application.Tests/Ordering/` (`OrderServiceTests`, `StandingOrderServiceTests`, `FarmBoxServiceTests`, `AdminOrderServiceTests`, `OrderJobServiceTests`, `UndeliveredOrdersTests`).

Frontends:
- buyer website: `apps/web/src/app/[locale]/order/` ("Repeat every week" in the summary), `apps/web/src/app/[locale]/standing-order/`, `apps/web/src/app/[locale]/farm-boxes/` (boxes with this week's contents, subscribe, switch, pause, resume, cancel; a note on orders filled in from a box), and the "My orders" list on `/account`; an order on hold shows "Waiting for payment" with the amount missing, the deadline and a link to the wallet (`/orders?id=…`);
- admin app: `apps/admin/src/pages/farm-boxes/` (boxes, weekly contents with the estimate, send) and `apps/admin/src/pages/orders/` (a "Standing" or "Farm box" tag on orders filled in automatically; "On hold" filter, with the deadline and Release / Cancel buttons in `HeldOrderActions`).

## What's next

- **Farm boxes:** copy last week's contents into a new week, a delivery-slot preference, and box sizes per household.
- **Editing a standing order line by line** (today it is replaced from an order) and an **admin list of standing orders**, if ops need them.
- **A preferred slot on the standing order** (today every order starts at the organization's default, and a buyer who always wants the other slot changes it each week).

More detail: [docs/architecture.md](../architecture.md), sections 4.3, 4.4 and 5.
