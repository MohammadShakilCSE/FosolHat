# Cycles module

**Status:** done (schedules, cycles, automatic open and lock). Weekly price lists are built, in [Catalog](catalog.md#pricelist-domaincatalogpricelistcs-and-priceitem-priceitemcs).

## What it does

Cycles is the **weekly rhythm** of the business. A *cycle schedule* such as "Main: opens Saturday 00:00, cut-off Tuesday 22:00, harvest Thursday, delivery Friday" produces one *cycle* every week. Orders, prices, harvests and deliveries will all belong to a cycle.

- Schedules are **data, not code**: admins create and change them through the API.
- **All days and times are Bangladesh time** (`Asia/Dhaka`, UTC+6, no daylight saving). The database stores moments in UTC (`opens_at`, `cutoff_at`) and calendar days as dates (`harvest_date`, `delivery_date`).
- **Several cycles can be open at once**, one per active schedule (e.g. Main and, later, Top-up).
- A background job **opens** each schedule's new cycle at its open time and **locks** it at its cut-off. Both can be switched off at runtime.

**Who uses it:** the buyer website shows the current cycle and a countdown to its cut-off (`GET /cycles/current`). Ops and admins manage schedules and move cycles through their steps. Later, Ordering will refuse changes after the cut-off, and Supply, Fulfillment and Money will advance the cycle when their step is done.

## Entities and rules

### CycleSchedule (`Domain/Cycles/CycleSchedule.cs`)

| Field | Rule |
|---|---|
| `Name` | Required, at most 50 characters, unique (`cycle_schedule.name_taken`) |
| `OpenDay`, `OpenTime` | When ordering opens each week |
| `CutoffDay`, `CutoffTime` | When ordering closes. Must be after the opening: on the same weekday the time must be later (`cycle_schedule.cutoff_before_open`). The cut-off is always within 7 days after the opening |
| `HarvestDay` | The first such day on or after the cut-off day |
| `DeliveryDay` | The first such day on or after the harvest day |
| `IsActive` | Inactive schedules create no new cycles; cycles already created carry on |

Changing a schedule affects only cycles created afterwards.

- `LatestOpenDate(now)`: the date of the most recent opening at or before now. On the open day but before the open time, that is last week's date.
- `CreateCycle(openDate)`: works out every date of the cycle from the schedule. Example for Main, opening Saturday 5 Dec 2026: opens 4 Dec 18:00 UTC, cut-off 8 Dec 16:00 UTC (Tuesday 22:00 Dhaka), harvest Thursday 10 Dec, delivery Friday 11 Dec.

### Cycle (`Domain/Cycles/Cycle.cs`)

One week of one schedule. Its dates never change after it is created; only its status moves forward:

```
Open → Locked → Allocated → Harvesting → InTransit → Delivered → Settled
```

| Method | Rule | Error code |
|---|---|---|
| `Lock(now)` | Only from `Open`, and only once the cut-off has passed | `cycle.not_open`, `cycle.cutoff_not_reached` |
| `Advance(now)` | Moves to the next status. From `Open` it is `Lock` (so the cut-off rule applies). There is no step after `Settled` | `cycle.already_settled` |
| `IsAcceptingOrders(now)` | `Open` and before the cut-off | |

A schedule has **at most one cycle per open date** (unique index). This is what makes the open job safe to run every minute.

## Background jobs

`CycleJobsBackgroundService` (Infrastructure) runs once at startup and then every minute. Each run, in this order:

1. **Lock:** every `Open` cycle whose cut-off has passed becomes `Locked`. Skipped while `cycles.auto_lock_enabled` is false.
2. **Open:** for each active schedule, create the cycle for its latest open date if it doesn't exist yet. Skipped while `cycles.auto_open_enabled` is false.

Rules:
- **Idempotent:** a cycle that already exists is not created again, so a repeated or delayed run is harmless.
- **No cycles that are already closed:** if the cut-off of this week's cycle has passed (e.g. the schedule was created on Wednesday), nothing is created; the next cycle opens next week.
- **A failed run is logged at Error and retried a minute later.** It doesn't stop the job.

`POST /admin/cycles/run-jobs` runs both steps at once, ignoring the switches, so ops can catch up by hand.

## API

| Method | Path | Who | What it does | Success | Errors |
|---|---|---|---|---|---|
| GET | `/cycles/current` | Anyone (no login) | Cycles accepting orders now, earliest cut-off first. Empty list between cycles | 200 | |
| GET | `/admin/cycle-schedules` | Ops, Admin | All schedules | 200 | 401, 403 |
| GET | `/admin/cycle-schedules/{id}` | Ops, Admin | One schedule | 200 | 401, 403, 404 |
| POST | `/admin/cycle-schedules` | Admin | Create a schedule | 201 | 400, 401, 403, 409 |
| PUT | `/admin/cycle-schedules/{id}` | Admin | Change a schedule (new cycles only) | 200 | 400, 401, 403, 404, 409 |
| POST | `/admin/cycle-schedules/{id}/deactivate` | Admin | Stop creating cycles | 204 | 401, 403, 404 |
| POST | `/admin/cycle-schedules/{id}/activate` | Admin | Start creating cycles again | 204 | 401, 403, 404 |
| GET | `/admin/cycles?scheduleId=&status=` | Ops, Admin | Latest 100 cycles, newest first; both filters optional | 200 | 400, 401, 403 |
| GET | `/admin/cycles/{id}` | Ops, Admin | One cycle | 200 | 401, 403, 404 |
| POST | `/admin/cycles/{id}/advance` | Ops, Admin | Move the cycle to its next status | 200 | 401, 403, 404, 409 |
| POST | `/admin/cycles/run-jobs` | Ops, Admin | Lock and open now; returns `{ cyclesOpened, cyclesLocked }` | 200 | 401, 403 |

Days are sent as text (`"Saturday"`), times as `"HH:mm"` or `"HH:mm:ss"`.

**Example request** (`POST /admin/cycle-schedules`):

```json
{ "name": "Main", "openDay": "Saturday", "openTime": "00:00", "cutoffDay": "Tuesday", "cutoffTime": "22:00",
  "harvestDay": "Thursday", "deliveryDay": "Friday" }
```

**Example response** (`GET /cycles/current`):

```json
[ { "id": "…", "scheduleId": "…", "scheduleName": "Main", "openDate": "2026-12-05",
    "opensAt": "2026-12-04T18:00:00+00:00", "cutoffAt": "2026-12-08T16:00:00+00:00",
    "harvestDate": "2026-12-10", "deliveryDate": "2026-12-11", "status": "Open",
    "statusChangedAt": "2026-12-04T18:00:12+00:00" } ]
```

## Error codes

| Code (`title` in the response) | HTTP | Meaning |
|---|---|---|
| `cycle_schedule.not_found` | 404 | No schedule with this id |
| `cycle_schedule.name_taken` | 409 | Another schedule already has this name |
| `cycle_schedule.cutoff_before_open` | 409 | Cut-off on the same weekday as the opening, at the same or an earlier time |
| `cycle.not_found` | 404 | No cycle with this id |
| `cycle.cutoff_not_reached` | 409 | Tried to lock (advance) an open cycle before its cut-off |
| `cycle.not_open` | 409 | Tried to lock a cycle that isn't open |
| `cycle.already_settled` | 409 | The cycle is settled; there is no next step |
| `request.conflict` | 409 | Someone (or the job) changed the cycle at the same moment. Reload and try again |
| *(validation)* | 400 | Missing name, name over 50 characters, unknown day, bad time |

## Database

Schema **`cycles`**. Migrations are in `FosolHat.Infrastructure/Cycles/Migrations/`, and the history table is `cycles.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `cycles.cycle_schedules` | `id`, `name`, `open_day`, `open_time`, `cutoff_day`, `cutoff_time`, `harvest_day`, `delivery_day`, `is_active` | PK `id`; **unique** `name`. Days are stored as text (`Saturday`) |
| `cycles.cycles` | `id`, `schedule_id`, `open_date`, `opens_at`, `cutoff_at`, `harvest_date`, `delivery_date`, `status`, `status_changed_at` | PK `id`; FK `schedule_id → cycle_schedules.id` (restrict); **unique** (`schedule_id`, `open_date`); index (`status`, `cutoff_at`) for the jobs; version = PostgreSQL's hidden `xmin` column |

## Runtime settings

Changed by admins through `/admin/settings` without a restart (declared in `CyclesRuntimeSettings.cs`, stored by [Settings](settings.md)):

| Key | Default | What it does |
|---|---|---|
| `cycles.auto_open_enabled` | `true` | Open new cycles automatically. Off = no new cycles until ops call `run-jobs` or switch it back on |
| `cycles.auto_lock_enabled` | `true` | Lock cycles automatically at their cut-off. Off = the cycle stays `Open` after the cut-off until ops lock it (orders still can't change: `IsAcceptingOrders` checks the cut-off) |

## Used by other modules

- **`BangladeshTime`** (`FosolHat.Domain.Common`): converts between UTC and Dhaka time. Use it for any "local day/time" rule; never `DateTime.Now` or the server's time zone.
- **`ICycleLookup`** (`FosolHat.Application.Common`): how other areas read a cycle. `GetAsync(cycleId)` returns a `CycleInfo` (id, schedule name, open date, cut-off, `IsOpen`) with `IsAcceptingOrders(now)`, or null. Cycles implements it in `FosolHat.Infrastructure/Cycles/CycleLookup.cs`. Catalog's price lists use it today; Ordering will use it to refuse order changes after the cut-off.

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Cycles/CycleSchedule.cs`, `Cycle.cs`, `CycleStatus.cs` | The business objects and rules |
| `FosolHat.Domain/Common/BangladeshTime.cs` | UTC ↔ Dhaka time |
| `FosolHat.Application/Cycles/CyclesRuntimeSettings.cs` | The two job switches |
| `FosolHat.Application/Cycles/Dtos/CycleScheduleDtos.cs`, `CycleDtos.cs` | API shapes with validation |
| `FosolHat.Application/Cycles/Interfaces/ICycleScheduleRepository.cs`, `ICycleRepository.cs`, `ICyclesUnitOfWork.cs` | Interfaces the services use |
| `FosolHat.Application/Cycles/Services/ICycleScheduleService.cs`, `CycleScheduleService.cs` | Schedule use cases; the unique-name check |
| `FosolHat.Application/Cycles/Services/ICycleService.cs`, `CycleService.cs` | Current cycles, list, advance |
| `FosolHat.Application/Cycles/Services/ICycleJobService.cs`, `CycleJobService.cs` | The open and lock jobs |
| `FosolHat.Infrastructure/Cycles/CyclesDbContext.cs` | EF Core context for schema `cycles`; also the unit of work |
| `FosolHat.Infrastructure/Cycles/*Repository.cs`, `*Configuration.cs` | The EF Core queries; tables, indexes, version |
| `FosolHat.Infrastructure/Cycles/CycleJobsBackgroundService.cs` | Runs the jobs every minute |
| `FosolHat.Infrastructure/Cycles/CycleLookup.cs` | Answers other areas' questions about a cycle (`ICycleLookup`) |
| `FosolHat.Api/Controllers/Cycles/CyclesController.cs` | `/cycles/current` |
| `FosolHat.Api/Controllers/Cycles/AdminCycleSchedulesController.cs`, `AdminCyclesController.cs` | `/admin/cycle-schedules/*`, `/admin/cycles/*` |

Tests: `backend/tests/FosolHat.Domain.Tests/Cycles/` (`CycleScheduleTests`, `CycleTests`: dates across the Dhaka/UTC boundary, status rules) and `backend/tests/FosolHat.Application.Tests/Cycles/` (`CycleServiceTests`, `CycleJobServiceTests`: idempotent open, no closed cycles, locking, with fake repositories).

## What's next

- **Ordering** uses `cutoff_at` to refuse changes after the cut-off.
- **Events** (cycle opened, cycle locked) through the outbox, once it exists, so Notifications can remind buyers before the cut-off.
- **Hangfire** may replace the every-minute background service when there are more jobs (dashboard, retries).
