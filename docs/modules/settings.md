# Settings module

**Status:** done. Identity's OTP settings are the first users; other business areas add theirs the same way.

## What it does

Settings lets admins **switch features on or off and change limits while the API is running**, without a code change or restart. Example: turn OTP login off on a test server, or allow more wrong code guesses.

- Each business area **declares** its settings in code: key, type, default, allowed range, description.
- Admins **see and change** them through `/admin/settings`, on the **Settings** page of the admin app (see "Admin app" below).
- The database stores **only the values an admin changed**. A setting without a row uses its default from code.
- Services **read** settings through `IAppSettings` (in `FosolHat.Application.Common.Settings`), so no business area depends on the Settings folders.

**Settings vs appsettings.json:**

| | Runtime settings (this area) | `appsettings.json` |
|---|---|---|
| Changed by | Admins, through the API | Developers / server config |
| Takes effect | Within 30 seconds | After a restart |
| Good for | Feature switches, limits, business numbers | Secrets, connection strings, safety locks |
| Never put here | Secrets (signing keys, API keys, passwords) | |

## Current settings

| Key | Type | Default | Allowed | What it does |
|---|---|---|---|---|
| `identity.otp.enabled` | Boolean | `true` | | Require an SMS code at login (on top of the password). Setting a password (sign-up, forgotten password) always needs the code. **Off only works where `Identity:AllowLoginWithoutOtp` is true (Development).** |
| `identity.otp.lifetime_minutes` | Integer | 5 | 1–30 | How long a code works |
| `identity.otp.resend_wait_seconds` | Integer | 60 | 0–3600 | Wait before another code can be requested |
| `identity.otp.max_codes_per_hour` | Integer | 5 | 1–50 | Codes per phone number per hour |
| `identity.otp.max_codes_per_hour_all_numbers` | Integer | 500 | 10–100,000 | Codes per hour to all numbers together before sign-up and forgotten-password codes stop for a while |
| `identity.otp.max_wrong_attempts` | Integer | 5 | 1–10 | Wrong guesses per code |
| `cycles.auto_open_enabled` | Boolean | `true` | | Open each schedule's new cycle automatically ([Cycles](cycles.md)) |
| `cycles.auto_lock_enabled` | Boolean | `true` | | Lock cycles automatically at their cut-off |
| `ordering.prepaid_hold_enabled` | Boolean | `true` | | Put a prepaid buyer's order on hold at the cut-off when their wallet doesn't cover it ([Ordering](ordering.md)) |
| `ordering.prepaid_hold_hours` | Integer | 12 | 1–72 | How long a held order waits for payment before it is cancelled |
| `fulfillment.proof_photo_required` | Boolean | `false` | | Drivers must add a photo at the door before marking a delivery delivered ([Fulfillment](fulfillment.md)) |
| `notifications.cutoff_reminder_hours` | Integer | 3 | 0–24 | How many hours before the cut-off buyers with a draft order get a reminder SMS; 0 = none ([Notifications](notifications.md)) |

Keep this table up to date when a business area adds a setting.

## How it works

```
Admin: PUT /admin/settings/identity.otp.enabled {"value":"false"}
  → SettingsAdminService checks the key exists and the value is allowed
  → saves the row in settings.app_settings, clears the cache, logs who changed what

Identity, on the next login:
  → _appSettings.GetAsync(IdentityRuntimeSettings.OtpEnabled)
  → AppSettingsReader: values come from memory (loaded with ONE query, kept 30 seconds)
  → false → no code needed
```

- **Cache:** all stored values are loaded with one query and kept in memory for 30 seconds. A change clears the cache on the server that made it, so it applies at once there. With several API servers, the others pick it up within 30 seconds.
- **Bad stored values** (e.g. a later version narrows a range from 1–20 to 1–10 while 15 is stored) are ignored, and the default is used.
- **Audit:** every change and reset is logged at Information: `Setting identity.otp.enabled changed from true to false by user <id>`.

## Admin app

`apps/admin/src/pages/settings/` (menu **Settings**, Admin only):

- Settings are grouped by business area, from the first part of the key (`identity.` → "Login (SMS codes)", `fulfillment.` → "Deliveries"; titles in `settingGroups.ts`, and an area missing there still shows under its key). A search box filters by key or description.
- Each row shows the description, the key, the value with its allowed range, the default, and when and by whom it was last changed (the admin's phone number, from `/admin/users?role=Admin`).
- **On/off** settings switch straight from the list after a confirmation; **numbers** open `SettingFormModal`. **Reset** (after a confirmation) puts the default back.

When a business area adds settings with a new key prefix, add its title to `areaTitles` in `settingGroups.ts`.

## API

All endpoints require the **Admin** role.

| Method | Path | What it does | Success | Errors |
|---|---|---|---|---|
| GET | `/admin/settings` | All settings, ordered by key, with current value, default, range, description | 200 | 401, 403 |
| GET | `/admin/settings/{key}` | One setting | 200 | 401, 403, 404 |
| PUT | `/admin/settings/{key}` | Change the value: body `{ "value": "false" }` | 200 | 400, 401, 403, 404 |
| DELETE | `/admin/settings/{key}` | Back to the default | 204 | 401, 403, 404 |

Values are always sent as text: `"true"`/`"false"` for Boolean, `"5"` for Integer. Boolean accepts any case (`"False"` is stored as `"false"`).

**Example response** (`GET /admin/settings/identity.otp.max_wrong_attempts`):

```json
{ "key": "identity.otp.max_wrong_attempts", "type": "Integer", "value": "5", "defaultValue": "5", "isDefault": true,
  "description": "Wrong guesses allowed per code before it stops working. ...",
  "minimum": 1, "maximum": 10, "updatedAt": null, "updatedByUserId": null }
```

## Error codes

| Code (`title` in the response) | HTTP | Meaning |
|---|---|---|
| `setting.not_found` | 404 | No business area declares this key |
| `setting.invalid_value` | 400 | Not `true`/`false`, not a whole number, or outside the allowed range. `detail` says what is allowed |
| *(validation)* | 400 | `value` missing or longer than 100 characters |

## Adding a setting to your module

1. **Declare it** in a static class in `FosolHat.Application/<Area>/`, like `IdentityRuntimeSettings`:

   ```csharp
   public static class OrderingRuntimeSettings
   {
       public static readonly IntegerSetting MaxLinesPerOrder = new(
           "ordering.max_lines_per_order",
           defaultValue: 50, minimum: 1, maximum: 500,
           "Most products one order may contain.");

       public static readonly SettingDefinition[] All = [MaxLinesPerOrder];
   }
   ```

   Keys are lowercase, dot-separated, and start with the business area name.

2. **Register it** in `FosolHat.Application/DependencyInjection.cs`, so it appears in `/admin/settings`:

   ```csharp
   AddRuntimeSettings(services, OrderingRuntimeSettings.All);
   ```

3. **Read it** in a service by injecting `IAppSettings`:

   ```csharp
   var maxLines = await _appSettings.GetAsync(OrderingRuntimeSettings.MaxLinesPerOrder, cancellationToken);
   ```

   In tests, substitute `IAppSettings` (see `AuthServiceTests` for returning every default).

4. **Add it to the table** in "Current settings" above.

**Before adding a switch that turns off a security feature**, add a safety lock in `appsettings.json` too (like `Identity:AllowLoginWithoutOtp`), so an admin click alone can't open the system in production.

## Database

Schema **`settings`**. Migrations are in `FosolHat.Infrastructure/Settings/Migrations/`, and the history table is `settings.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `settings.app_settings` | `id`, `key`, `value`, `updated_at`, `updated_by_user_id` | PK `id`; **unique** `key` |

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Settings/AppSetting.cs` | A stored value |
| `FosolHat.Application/Common/Settings/` | `SettingDefinition`, `BooleanSetting`, `IntegerSetting`, `IAppSettings`: used by every business area |
| `FosolHat.Application/Settings/Dtos/SettingDtos.cs` | API shapes |
| `FosolHat.Application/Settings/Interfaces/IAppSettingRepository.cs`, `ISettingsUnitOfWork.cs` | Interfaces the services use |
| `FosolHat.Application/Settings/Services/AppSettingsReader.cs` | `IAppSettings` for every business area; the 30-second cache |
| `FosolHat.Application/Settings/Services/ISettingsAdminService.cs`, `SettingsAdminService.cs` | List, change, reset; validation; audit log |
| `FosolHat.Infrastructure/Settings/SettingsDbContext.cs`, `AppSettingRepository.cs`, `AppSettingConfiguration.cs` | EF Core |
| `FosolHat.Api/Controllers/Settings/AdminSettingsController.cs` | `/admin/settings` |

Tests: `backend/tests/FosolHat.Application.Tests/Settings/`: value validation, the reader (defaults, cache, bad stored values) and the admin service.

Admin app: `apps/admin/src/pages/settings/SettingsPage.tsx`, `SettingFormModal.tsx`, `settingGroups.ts`.

## What's next

- More types (decimal for prices or fees, text) when a business area needs them.
- A change-history table, if the log isn't enough for audits.
