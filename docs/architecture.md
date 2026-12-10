# Fosol Hat — Basic Architecture (v0.1)

> Status: first draft for discussion. Items marked **[DEFAULT]** are assumptions chosen to unblock the design; change them freely.

## 1. System overview

```mermaid
flowchart LR
    subgraph Users
        B[Business buyers<br/>restaurants, shops]
        H[Households<br/>farm box]
        A[Hub agents]
        D[Delivery drivers]
        O[Fosol Hat team]
        F[Farmers<br/>basic phone]
    end

    subgraph Frontends
        WEB[Buyer website<br/>Next.js · Bangla + English]
        ADM[Admin + Field app<br/>React Vite · Ant Design<br/>/admin · /field]
    end

    API[Fosol Hat API<br/>ASP.NET Core · modular monolith]
    JOBS[Hangfire jobs<br/>same process]
    DB[(PostgreSQL)]
    OBJ[(Object storage<br/>photos, signatures)]

    subgraph External
        PAY[bKash · Nagad · SSLCommerz]
        SMS[SMS gateway]
        WA[WhatsApp Business BSP]
        MAP[Barikoi / Google Maps]
    end

    B --> WEB
    H --> WEB
    A --> ADM
    D --> ADM
    O --> ADM
    WEB --> API
    ADM --> API
    API --- JOBS
    API --> DB
    API --> OBJ
    API --> PAY
    JOBS --> SMS --> F
    JOBS --> WA --> B
    API --> MAP
```

**Key choices**

| Area | Choice |
|---|---|
| Backend | One ASP.NET Core Web API (modular monolith), EF Core, PostgreSQL |
| Jobs | Hangfire, Postgres storage, all schedules in `Asia/Dhaka` |
| Buyer site | Next.js (SSG catalogue + client-side cart/account) |
| Admin + field | One React (Vite) app; `/admin` for the team, `/field` mobile-first screens for hub agents and drivers **[DEFAULT: mobile web, not React Native, for the MVP]** |
| Auth | Phone + OTP → JWT (access + refresh). Roles: `Buyer`, `BusinessAdmin`, `HubAgent`, `Driver`, `Ops`, `Admin` |
| API contract | OpenAPI from .NET → generated TypeScript client + TanStack Query hooks |
| Files | S3-compatible object storage, pre-signed uploads |
| Hosting (pilot) | One VM with Docker Compose (API, web, admin, reverse proxy) + managed Postgres + Spaces/S3 |
| Observability | Serilog structured logs: console, daily log file, separate error-only file (see [backend guide §7](backend/README.md#7-logging)). OpenTelemetry (traces, metrics, log export) later. Hangfire dashboard |

## 2. Repository layout

```
FosolHat/
├── backend/
│   ├── FosolHat.slnx
│   ├── src/
│   │   ├── FosolHat.Domain/           # entities + business rules. References nothing.
│   │   ├── FosolHat.Application/      # use cases: services, DTOs, repository interfaces. References Domain.
│   │   ├── FosolHat.Infrastructure/   # EF Core (DbContexts, repositories, migrations), JWT, SMS. References Application.
│   │   └── FosolHat.Api/              # controllers, Program.cs, auth setup, error handling
│   └── tests/
│       ├── FosolHat.Domain.Tests/        # entity rule tests
│       ├── FosolHat.Application.Tests/   # service tests with fake repositories
│       └── FosolHat.ArchitectureTests/   # checks the rules in 2.1
├── apps/
│   ├── web/                         # Next.js buyer site
│   └── admin/                       # Vite: /admin + /field
├── packages/
│   └── api-client/                  # generated TS client
├── docs/
│   └── modules/                     # one page per business area (identity.md, catalog.md, ...)
└── docker-compose.yml
```

One PostgreSQL database; each business area has its own schema (`catalog`, `ordering`, …) and its own `DbContext`. A business area never queries another area's tables directly.

### 2.1 Backend structure

**Guiding rule: a junior developer with about 2 years of experience must be able to read the code.** We use **Clean Architecture**: four projects (layers), and dependencies point inward only.

```
   Api  ─────►  Application  ─────►  Domain
    │                ▲
    └──►  Infrastructure  (implements the interfaces declared in Application)
```

Inside every layer there is **one folder per business area** (Identity, Catalog, Settings, Cycles, …), so everything about Catalog is found in `Domain/Catalog`, `Application/Catalog`, `Infrastructure/Catalog` and `Api/Controllers/Catalog`:

```
FosolHat.Domain/Catalog/               Category, Product, ProductUnit          (data + business rules)
FosolHat.Application/Catalog/
├── Dtos/                              what the API sends and receives
├── Interfaces/                        ICategoryRepository, IProductRepository, ICatalogUnitOfWork
└── Services/                          IProductService + ProductService: the steps of each feature
FosolHat.Infrastructure/Catalog/       CatalogDbContext (also the unit of work), repositories,
                                       table configurations, Migrations/
FosolHat.Api/Controllers/Catalog/      AdminCategoriesController, AdminProductsController
```

Each layer registers its classes in one file: `Application/DependencyInjection.cs` (`AddApplication`) and `Infrastructure/DependencyInjection.cs` (`AddInfrastructure`), both called from `Program.cs`.

**One request:** `AdminProductsController` → `IProductService.DeactivateAsync` → `IProductRepository.GetByIdAsync` → `product.Deactivate()` → `ICatalogUnitOfWork.SaveChangesAsync()` → 204. If a rule is broken, the entity throws `BusinessRuleException`, and `AppExceptionHandler` in the API turns it into a 409 JSON error with a code such as `order.cutoff_passed`, which the frontend translates.

**Rules** (1–5 are checked by `FosolHat.ArchitectureTests`)
1. Domain references no other project and no EF Core, ASP.NET Core or Microsoft.Extensions packages. Business rules are entity methods, so they exist in one place.
2. Application references only Domain. Services depend on repository and unit-of-work interfaces, never on the DbContext or EF Core, so they can be unit-tested with fakes.
3. EF Core lives only in Infrastructure.
4. Controllers depend on service interfaces; they never touch repositories, Infrastructure or EF Core.
5. A business area's folder never uses another area's folder (e.g. `Application/Catalog` never uses `Application/Identity`). What all areas share is in the `Common` folders.
6. Controllers return DTOs, never entities.

**Conventions**
- One service and one repository per main entity (`ProductService`, `ProductRepository`). Repositories are specific: only the methods services need, with no generic `IRepository<T>` and no `IQueryable`. Child rows are saved through their parent.
- One unit of work per business area (`ICatalogUnitOfWork`), implemented by the area's DbContext. A service calls `SaveChangesAsync` once at the end, so all changes are saved together.
- Hangfire jobs call the same services as controllers.
- No MediatR, no AutoMapper. Mapping is a static `Dto.From(entity)`.
- Errors are exceptions: `BusinessRuleException` (409, Domain) and `NotFoundException` (404), `ForbiddenException` (403), `BadRequestException` (400), `UnauthorizedException` (401), `TooManyRequestsException` (429) from Application. Anything else is a 500.
- External providers (bKash, Nagad, SSLCommerz, SMS, WhatsApp, maps, storage) each get an interface in Application and an implementation in Infrastructure, so tests can use fakes.
- Time comes from the injected .NET `TimeProvider`, never `DateTime.Now`. All schedule logic uses `Asia/Dhaka`.
- Cross-area reads go through a small read-only interface in `Application/Common` returning a plain record, implemented by the owning area in Infrastructure (e.g. `ICycleLookup`). Cross-area writes go through events (outbox), never another area's `DbContext`.
The `backend-module` skill in `.claude/skills/` has step-by-step instructions and complete example code.

**Local development:** `docker compose up -d` starts PostgreSQL on port 5433 (5432 is often taken by a locally installed PostgreSQL). Run the API with the `http` launch profile. In Development it applies migrations on startup and serves interactive API docs at http://localhost:5080/scalar.

## 3. Modules

| Module | Owns | Main responsibilities |
|---|---|---|
| **Identity** | users, organizations, memberships, OTP | Phone login, roles, business accounts with multiple staff, hub/agent scoping |
| **Catalog** | products, categories, units, price lists | Product master; one published price list per cycle and market (farmer price + buyer price) |
| **Cycles** | cycle schedules, cycles | Weekly/top-up run templates, cycle state machine, cut-off times |
| **Ordering** | standing orders, orders, subscriptions | Standing-order templates, weekly order generation, edit/skip until cut-off, lock |
| **Supply** | hubs, farmers, farmer crops, allocations, harvest logs | Demand per hub, allocation to farmers, harvest weigh/grade/photo |
| **Fulfillment** | shipments, crates, deliveries, proof of delivery | Packing lists, crate QR labels, truck run, delivery slots, signature + accepted qty |
| **Money** | ledger, wallets, payments, invoices, payouts | Prepaid wallets, charges at lock, credit terms, weekly invoices, refunds/credits, farmer payout batches |
| **Notifications** | templates, outbox | SMS + WhatsApp through one interface, retry, delivery status |
| **Support** | complaints | Photo complaints within 24 h, resolution → Money |

Cross-module reactions use **in-process domain events** written to an outbox table (e.g. `OrderLocked` → Money charges wallet, Notifications sends confirmation).

## 4. The weekly cycle

### 4.1 Schedules

| Schedule | Opens | Cut-off | Farmers told | Harvest & pack | Delivery |
|---|---|---|---|---|---|
| **Main** | Sat 00:00 | **Tue 22:00** | Wed | Thu (truck leaves Thu night) | Fri — B2B 6–10 am, homes 2–8 pm |
| **Top-up** (later) | Wed 00:00 | Sat 22:00 | Sun | Mon | Tue |

Schedules are data, not code. A `Cycle` is one run of a schedule; two cycles can be open at once.

### 4.2 Cycle state machine

```mermaid
stateDiagram-v2
    [*] --> Open: job creates cycle,<br/>price list published
    Open --> Locked: cut-off job
    Locked --> Allocated: demand totals +<br/>farmer allocations confirmed
    Allocated --> Harvesting: harvest day
    Harvesting --> InTransit: truck dispatched
    InTransit --> Delivered: all deliveries closed
    Delivered --> Settled: complaint window over,<br/>payouts + invoices done
    Settled --> [*]
```

### 4.3 Order state machine

```mermaid
stateDiagram-v2
    [*] --> Draft: generated from standing order<br/>or created by buyer
    Draft --> Skipped: buyer skips week
    Draft --> Cancelled
    Draft --> Locked: cut-off (price snapshot,<br/>wallet charged / credit checked)
    Locked --> OnHold: prepaid, not enough balance
    OnHold --> Locked: paid before Wed 08:00
    OnHold --> Cancelled: unpaid at Wed 08:00
    Locked --> Packed
    Packed --> OutForDelivery
    OutForDelivery --> Delivered: signature + accepted qty
    Delivered --> Closed: 24 h complaint window over
    Closed --> Invoiced: credit buyers (weekly invoice)
    Closed --> [*]
    Invoiced --> [*]
```

**[DEFAULT]** An unpaid prepaid order is held until Wed 08:00, then cancelled, before demand totals run.

### 4.4 Weekly flow

```mermaid
sequenceDiagram
    autonumber
    participant J as Jobs
    participant O as Ordering
    participant M as Money
    participant S as Supply
    participant N as Notifications
    participant A as Hub agent
    participant FL as Fulfillment
    participant D as Driver

    J->>O: Sat 00:00 open cycle, copy standing orders into Draft orders
    Note over O: Buyers edit / skip until Tue 22:00
    J->>O: Tue 22:00 lock orders (snapshot prices)
    O->>M: OrderLocked → charge wallet / check credit limit
    O->>N: confirmation SMS/WhatsApp
    J->>S: Wed 08:00 demand totals per hub × product × grade
    S->>A: suggested allocation per farmer
    A->>S: confirm allocations
    S->>N: SMS each farmer: qty + agreed price
    A->>S: Thu weigh, grade, photo → HarvestLog
    S->>FL: shortfall/surplus → adjust order lines
    A->>FL: pack per buyer, scan crate QR
    FL->>FL: Thu night shipment dispatched
    D->>FL: Fri deliver, accepted qty, signature
    FL->>M: delivered qty → final amount, refund difference to wallet
    J->>M: Sat payout batch for farmers (CSV) + weekly invoices
```

## 5. Data model (MVP)

```mermaid
erDiagram
    ORGANIZATION ||--o{ MEMBERSHIP : has
    USER ||--o{ MEMBERSHIP : has
    ORGANIZATION ||--o{ ADDRESS : has
    ORGANIZATION ||--o{ STANDING_ORDER : sets
    STANDING_ORDER ||--o{ STANDING_ORDER_LINE : contains

    CYCLE_SCHEDULE ||--o{ CYCLE : runs
    CYCLE ||--o{ PRICE_LIST : has
    PRICE_LIST ||--o{ PRICE_ITEM : contains
    PRODUCT ||--o{ PRICE_ITEM : priced

    CYCLE ||--o{ ORDER : contains
    ORGANIZATION ||--o{ ORDER : places
    ORDER ||--o{ ORDER_LINE : contains
    PRODUCT ||--o{ ORDER_LINE : ordered

    HUB ||--o{ FARMER : serves
    HUB ||--o{ HUB_AGENT : staffed_by
    FARMER ||--o{ FARMER_CROP : grows
    CYCLE ||--o{ ALLOCATION : plans
    FARMER ||--o{ ALLOCATION : receives
    ALLOCATION ||--o{ HARVEST_LOG : produces

    CYCLE ||--o{ SHIPMENT : ships
    SHIPMENT ||--o{ CRATE : carries
    ORDER ||--o{ CRATE : packed_in
    CRATE ||--o{ CRATE_ITEM : holds
    HARVEST_LOG ||--o{ CRATE_ITEM : sourced_from
    ORDER ||--o| DELIVERY : delivered_by

    LEDGER_ACCOUNT ||--o{ LEDGER_ENTRY : records
    ORGANIZATION ||--o{ INVOICE : billed
    PAYOUT_BATCH ||--o{ PAYOUT : contains
    FARMER ||--o{ PAYOUT : paid
    ORDER_LINE ||--o{ COMPLAINT : about
```

### Key tables and fields

| Table | Important fields |
|---|---|
| `organization` | id, type (`Restaurant`, `Shop`, `Household`), name, payment_terms (`Prepaid`/`Credit7`), credit_limit, is_trusted |
| `product` | id, name_bn, name_en, category, unit (`kg`, `piece`, `dozen`), is_active |
| `cycle_schedule` | id, name, open_rule, cutoff_rule, harvest_day, delivery_day |
| `cycle` | id, schedule_id, week_start, cutoff_at, status |
| `price_item` | price_list_id, product_id, market (`Dhaka`/`HubLocal`), farmer_price, buyer_price, grade_a_premium_pct |
| `standing_order_line` | standing_order_id, product_id, quantity |
| `order` | id, cycle_id, organization_id, source (`Standing`/`Manual`/`FarmBox`), status, delivery_slot, total_estimated, total_final |
| `order_line` | order_id, product_id, grade, qty_ordered, qty_allocated, qty_delivered, unit_price (snapshot at lock) |
| `farmer` | id, hub_id, name, phone, bkash_number, nid (optional), quality_score |
| `allocation` | cycle_id, hub_id, farmer_id, product_id, qty_planned, farmer_price |
| `harvest_log` | id (client UUID), allocation_id, weight, grade (`A`/`B`/`Reject`), photo_url, crate_qr, agent_id, logged_at |
| `crate` | qr_code, order_id, shipment_id, hub_id, status |
| `delivery` | order_id, driver_id, delivered_at, receiver_name, signature_url, gps, accepted qty per line (JSON or child table) |
| `ledger_entry` | id, journal_id, account_id, amount (+/-), reason, ref_type, ref_id, created_at |
| `invoice` | organization_id, period, amount, due_at, status |
| `payout` | batch_id, farmer_id, amount, bkash_number, status, provider_ref |
| `complaint` | order_line_id, photo_url, reason, status, resolution (`Refund`/`Credit`/`Rejected`), deadline_at |
| `notification_outbox` | channel (`Sms`/`WhatsApp`), to, template, payload, status, attempts |

**Rules**
- Money stored as `numeric(12,2)` BDT; all money movement goes through the ledger (wallet balance = sum of entries).
- `order_line.unit_price` is copied at lock and never changes.
- `harvest_log` and `ledger_entry` are append-only; corrections are new rows.
- All ids are UUIDs (field app can create them offline later).

## 6. Money flows

| Event | Ledger effect |
|---|---|
| Buyer tops up wallet (bKash) | bKash clearing → buyer wallet |
| Order locked (prepaid) | buyer wallet → order receivable (estimated total) |
| Delivered less than ordered | difference back to buyer wallet |
| Complaint resolved as credit/refund | platform → buyer wallet (or credit note on invoice) |
| Credit buyer weekly | invoice for delivered amount minus credit notes, due in 7 days |
| Harvest accepted | platform → farmer payable (weight × price, +10 % for grade A) |
| Payout batch | farmer payable → bKash payout clearing |

**[DEFAULT]** MVP payouts: system generates a CSV that ops uploads to the bKash merchant bulk-payment portal, then marks the batch as paid. API disbursement later.

## 7. Background jobs

| Job | When | Does |
|---|---|---|
| `OpenCycle` | Schedule open time | Create cycle, publish price list, generate draft orders from standing orders and farm boxes |
| `CutoffReminder` | Tue 18:00 | Remind buyers with draft orders |
| `LockOrders` | Cut-off | Lock orders, snapshot prices, charge wallets / check credit |
| `ReleaseHeldOrders` | Wed 08:00 | Cancel unpaid held orders |
| `BuildDemand` | Wed 08:00 | Demand per hub × product × grade, suggested allocations |
| `NotifyFarmers` | When allocations confirmed | SMS quantity + price |
| `CloseComplaintWindow` | Hourly | Close delivered orders older than 24 h |
| `BuildPayoutBatch` | Sat | Farmer payouts from accepted harvest |
| `IssueInvoices` | Weekly | Invoices for credit buyers |
| `SendNotifications` | Every minute | Drain outbox with retries |
| `ReconcilePayments` | Nightly | Match bKash/Nagad records |

All jobs are idempotent (safe to run twice).

## 8. API surface (first cut)

```
Auth        POST /auth/login/start · /auth/login · /auth/otp/request · /auth/password/set · /auth/refresh
Catalog     GET  /catalog?cycleId=&market=
Cycles      GET  /cycles/current
Ordering    GET|PUT /standing-order
            GET  /orders/current · PATCH /orders/{id}/lines · POST /orders/{id}/skip
            GET  /orders · GET /orders/{id}
FarmBox     GET|PUT /subscriptions/me · POST /subscriptions/me/skip|pause
Money       POST /wallet/topups (bKash/Nagad) · GET /wallet · GET /invoices
Payments    POST /webhooks/bkash · /webhooks/nagad · /webhooks/sslcommerz
Support     POST /complaints (photo) · GET /complaints

Field       GET  /field/hub/allocations?cycleId=
            POST /field/harvest-logs
            POST /field/farmers · GET /field/farmers
            GET  /field/packing-list · POST /field/crates/{qr}/pack
            GET  /field/deliveries/today · POST /field/deliveries/{id}/complete

Admin       /admin/products · /admin/price-lists · /admin/cycles/{id}/demand
            /admin/allocations · /admin/shipments · /admin/payout-batches
            /admin/organizations/{id}/terms · /admin/complaints
Uploads     POST /uploads/presign
```

## 9. Frontend screens (MVP)

**Buyer website (`apps/web`)**
1. Home: this week's produce, prices, cut-off countdown
2. Product page: photo, grade, hub/village, harvest day
3. Standing order editor (business) — "this week only" vs "every week", skip week
4. Cart and checkout (households) — slot, payment method
5. Farm box — size, pause, skip
6. My orders — status, receipts, report a problem with photo
7. Wallet and invoices

**Admin (`apps/admin/admin`)**: products, weekly prices, cycle dashboard (demand per hub), allocations, shipments and packing lists, buyers and credit terms, complaints, payout batches.

**Field (`apps/admin/field`)**, mobile-first:
- Agent: farmer list/register, today's allocations, harvest log (weight, grade, camera, crate QR scan), packing list
- Driver: today's route, delivery screen (accepted qty per line, signature canvas, photo)

## 10. Defaults chosen (change as needed)

1. Field app = mobile web inside the admin app; React Native later if hub connectivity is poor.
2. Prices published once per cycle and never edited after the cycle opens.
3. Unpaid prepaid orders held until Wed 08:00, then cancelled.
4. B2B packed per buyer at the hub; household boxes sorted in the Dhaka warehouse.
5. Farmer payouts via CSV bulk upload in the MVP.
6. Farmers have no login; agents manage their records, farmers get SMS only.
7. Crate labels are pre-printed QR stickers bound to an order by scanning.

## 11. Out of scope for MVP

Buyer mobile app, offline mode, Bluetooth scale, IVR voice, demand forecasting, dynamic pricing, fish/dairy cold chain, top-up run (modelled but not switched on), bKash disbursement API.
