# Identity module

**Status:** login, tokens, roles and admin user management are done. Organizations (business accounts with staff) come next (see [What's next](#whats-next)).

## What it does

Identity answers two questions for the whole API: **who is calling** and **what may they do**.

- **Login without passwords.** A user types their mobile number, receives a 6-digit code by SMS, and sends it back. The first login of a number creates the account automatically.
- **Tokens.** After login the app gets a short-lived **access token** (JWT, 15 minutes) for API calls and a long-lived **refresh token** (30 days) to get new access tokens without another SMS.
- **Roles.** Every user has one role: `Buyer`, `HubAgent`, `Driver`, `Ops` or `Admin`. Controllers check it with `[Authorize(Roles = Roles.X)]`.
- **Admin user management.** Admins list users, change roles, and block or unblock accounts.

**Who uses it:** every app (buyer website, hub agent app, driver app, admin app). Other modules never call Identity's services or tables. They get the caller through `ICurrentUser` and protect endpoints with the `Roles` constants (both in `FosolHat.Application.Common`).

## How login works

```
App                                   API
 │ POST /auth/otp/request {phone}  →   creates a code, stores its hash, sends SMS
 │ ← 202 {otpRequired: true, expiresInSeconds: 300, resendAfterSeconds: 60}
 │ POST /auth/otp/verify {phone, code} →  checks the code; creates the user on first login
 │ ← 200 {accessToken, refreshToken, user}
 │
 │ GET /anything  Authorization: Bearer <accessToken>
 │ ... 15 minutes later the access token expires (401) ...
 │ POST /auth/refresh {refreshToken} →  old refresh token is revoked, new pair returned
 │ ← 200 {accessToken, refreshToken, user}
 │
 │ POST /auth/logout {refreshToken}  →  refresh token revoked
```

**Development:** no SMS is sent. The code is written to the API console and log file as a warning:

```
[WRN] LogOtpSender: DEVELOPMENT ONLY - no SMS sent. Login code for +8801712345678: 042917
```

### Switching OTP off (Development only)

An admin can set the runtime setting `identity.otp.enabled` to `false` (`PUT /admin/settings/identity.otp.enabled`, see [Settings](settings.md)). Then:
- `/auth/otp/request` sends nothing and answers `{ "otpRequired": false, ... }`. The app skips the code screen.
- `/auth/otp/verify` accepts a request **without** `code`. Anyone who types a phone number is logged in as that user.
- Every such login is logged as a warning: `User <id> logged in WITHOUT an SMS code`.

**Safety lock:** this only works on servers where `Identity:AllowLoginWithoutOtp` is `true` in appsettings (Development). Everywhere else the code is always required, whatever the setting says, so one wrong click in the admin app cannot open every account in production.

### Admin in Development

The number `01700000000` becomes **Admin** on its first login (setting `Identity:AdminPhoneNumbers` in `appsettings.Development.json`), so you can try the admin endpoints locally. In Scalar, paste the `accessToken` into the **Authentication → Bearer** box.

## Entities and rules

### User (`Domain/Identity/User.cs`)

| Field | Type | Notes |
|---|---|---|
| `Id` | Guid | Created in C#. The `sub` claim in the access token |
| `PhoneNumber` | text, max 20 | Always `+8801XXXXXXXXX`, **unique** |
| `Role` | `Buyer`, `HubAgent`, `Driver`, `Ops`, `Admin` | Stored and sent as text |
| `IsActive` | bool | False = blocked by an admin |
| `CreatedAt` | time | First login |
| `LastLoginAt` | time, nullable | Last SMS login (refresh does not count) |

**Rules:**
- **Phone numbers are normalized** (`Domain/Identity/PhoneNumber.cs`): `01712345678`, `8801712345678` and `+880 1712-345678` are the same user. Only Bangladeshi mobile numbers (`013`–`019`) are accepted.
- A new user is a **Buyer**, unless their number is in `Identity:AdminPhoneNumbers` (then **Admin**). The setting only matters on first login; afterwards roles change through `/admin/users`.
- **Users are never deleted**, because orders and payments will point to them. Block them instead.
- A blocked user cannot log in or refresh (`user.deactivated`). Blocking also revokes all their refresh tokens, so they are out within 15 minutes (when the access token expires).
- An admin cannot change their own role or block themselves (`user.cannot_change_self`), so nobody locks themselves out by accident.
- A role change takes effect at the user's **next refresh** (within 15 minutes), because the role is stored inside the access token.

### OtpCode (`Domain/Identity/OtpCode.cs`)

| Field | Type | Notes |
|---|---|---|
| `PhoneNumber` | text, max 20 | Normalized |
| `CodeHash` | text, 64 | SHA-256 of `phone:code`. **The code itself is never stored** |
| `CreatedAt`, `ExpiresAt` | time | Valid for **5 minutes** |
| `FailedAttempts` | int | Wrong guesses so far |
| `UsedAt` | time, nullable | Set when the code logs someone in |

**Rules** (the numbers are defaults; admins can change them at runtime, see [Runtime settings](#runtime-settings)):
- Only the **latest** code for a number counts. Asking for a new code makes the previous one useless.
- **Resend wait:** 60 seconds between codes for the same number (`otp.too_soon`).
- **Hourly limit:** at most 5 codes per number per hour (`otp.too_many_requests`). This keeps SMS costs down and stops someone flooding a phone.
- **5 wrong guesses** and the code is dead, even if the next guess is right (`otp.too_many_attempts`). Without this, someone could try all 1,000,000 codes.
- A code works **once**.
- The wrong-guess counter is saved **before** the error is returned. Many guesses sent at the same moment can't share one counter value: the table has a version (`xmin`), so only one save wins and the others get `request.conflict` (409).

### RefreshToken (`Domain/Identity/RefreshToken.cs`)

| Field | Type | Notes |
|---|---|---|
| `UserId` | Guid | Owner |
| `TokenHash` | text, 64 | SHA-256 of the token. **The token itself is never stored** |
| `CreatedAt`, `ExpiresAt` | time | Valid for **30 days** |
| `RevokedAt` | time, nullable | Set when used, logged out, or revoked by an admin |

**Rules:**
- **Rotation:** each refresh token works **once**. `/auth/refresh` revokes it and returns a new one. The app must always store the newest.
- **Reuse detection:** if a revoked token is used again, someone probably copied it. Identity then revokes **all** of the user's refresh tokens (logged out on every device) and returns `token.revoked`. The real user logs in again with SMS.
- Logout is idempotent: unknown or already revoked tokens still return 204.

## API

| Method | Path | Who | What it does | Success | Errors |
|---|---|---|---|---|---|
| POST | `/auth/otp/request` | anyone | Send a login code | 202 | 400, 429 |
| POST | `/auth/otp/verify` | anyone | Log in with the code | 200 | 400, 401, 403, 409 |
| POST | `/auth/refresh` | anyone with a refresh token | New token pair | 200 | 400, 401, 403, 409 |
| POST | `/auth/logout` | anyone with a refresh token | Revoke the refresh token | 204 | 400 |
| GET | `/auth/me` | logged in | The current user | 200 | 401 |
| GET | `/admin/users?role=` | Admin | List users, newest first | 200 | 401, 403 |
| GET | `/admin/users/{id}` | Admin | One user | 200 | 401, 403, 404 |
| PUT | `/admin/users/{id}/role` | Admin | Change role | 200 | 400, 401, 403, 404, 409 |
| POST | `/admin/users/{id}/deactivate` | Admin | Block + revoke refresh tokens | 204 | 401, 403, 404, 409 |
| POST | `/admin/users/{id}/activate` | Admin | Unblock | 204 | 401, 403, 404 |

**Rate limit:** the `/auth/*` endpoints except `/auth/me` allow **20 requests per minute per IP address** (429 when exceeded). This is on top of the per-number limits above.

**401 vs 403:** 401 = we don't know who you are (no token, expired, wrong code). 403 = we know who you are, but you may not do this (wrong role, blocked account).

**Example: log in**

```http
POST /auth/otp/verify
Content-Type: application/json

{ "phoneNumber": "01712345678", "code": "042917" }
```

```json
200 OK
{ "accessToken": "eyJhbGciOiJIUzI1NiIs...", "accessTokenExpiresAt": "2026-12-08T08:15:00+00:00",
  "refreshToken": "q9Vx3...", "refreshTokenExpiresAt": "2027-01-07T08:00:00+00:00",
  "user": { "id": "01a251b5-6387-711a-a40a-62c039f853d4", "phoneNumber": "+8801712345678",
            "role": "Buyer", "isActive": true, "createdAt": "...", "lastLoginAt": "..." } }
```

**What's inside the access token** (claims): `sub` = user id, `role`, `phone_number`, plus `iss`, `aud`, `exp`.

## Error codes

| Code (`title` in the response) | HTTP | Meaning |
|---|---|---|
| `otp.code_required` | 400 | `/auth/otp/verify` without `code` while OTP is required |
| `otp.too_soon` | 429 | A code was sent less than 60 seconds ago |
| `otp.too_many_requests` | 429 | 5 codes were sent to this number in the last hour |
| `otp.invalid` | 401 | Wrong code, already used, or no code was requested |
| `otp.expired` | 401 | The code is older than 5 minutes |
| `otp.too_many_attempts` | 401 | 5 wrong guesses; ask for a new code |
| `token.invalid` | 401 | Unknown refresh token |
| `token.expired` | 401 | The refresh token is older than 30 days |
| `token.revoked` | 401 | The refresh token was already used or logged out. All of the user's sessions are now revoked |
| `user.deactivated` | 403 | The account is blocked |
| `user.not_found` | 404 | No user with this id |
| `user.cannot_change_self` | 409 | Admins can't change their own role or block themselves |
| `request.conflict` | 409 | The same code or token was used twice at the same moment; try again |
| `phone.invalid` | 400 | Not a Bangladeshi mobile number (only when a service is called without the controller's validation) |
| *(validation)* | 400 | Phone number or code format, missing refresh token, unknown role |
| *(no body)* | 429 | More than 20 requests per minute from this IP |

## Database

Schema **`identity`**. Migrations are in `FosolHat.Infrastructure/Identity/Migrations/`, and the history table is `identity.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `identity.users` | `id`, `phone_number`, `role`, `is_active`, `created_at`, `last_login_at` | PK `id`; **unique** `phone_number` |
| `identity.otp_codes` | `id`, `phone_number`, `code_hash`, `created_at`, `expires_at`, `failed_attempts`, `used_at` | PK `id`; index (`phone_number`, `created_at`); version = PostgreSQL's hidden `xmin` column |
| `identity.refresh_tokens` | `id`, `user_id`, `token_hash`, `created_at`, `expires_at`, `revoked_at` | PK `id`; **unique** `token_hash`; FK `user_id → users.id` (restrict); version = `xmin` |

Old `otp_codes` and expired `refresh_tokens` rows are not cleaned up yet (see What's next).

## Settings

Section `Identity` in `appsettings.json`. **The API refuses to start** when the signing key is missing or no SMS sender is configured.

| Setting | Default | Notes |
|---|---|---|
| `Jwt:Issuer`, `Jwt:Audience` | `fosolhat-api`, `fosolhat-apps` | Checked on every request |
| `Jwt:SigningKey` | empty (dev value in `appsettings.Development.json`) | **At least 32 characters. Production: set the environment variable `Identity__Jwt__SigningKey`; never commit it.** Changing it logs everyone out within 15 minutes |
| `Jwt:AccessTokenMinutes` | 15 | |
| `Jwt:RefreshTokenDays` | 30 | |
| `LogOtpCodesInsteadOfSending` | false (true in Development) | Writes codes to the log. Never in production |
| `AdminPhoneNumbers` | `[]` (`["01700000000"]` in Development) | Become Admin on first login |
| `AllowLoginWithoutOtp` | false (true in Development) | Safety lock: only when true can the runtime setting `identity.otp.enabled` switch OTP off. **Keep false in production** |

## Runtime settings

Changed by admins through `/admin/settings` without a restart (declared in `IdentityRuntimeSettings.cs`, stored by [Settings](settings.md)):

| Key | Default | Allowed | What it does |
|---|---|---|---|
| `identity.otp.enabled` | `true` | true/false | Require an SMS code (off only works with `AllowLoginWithoutOtp`) |
| `identity.otp.lifetime_minutes` | 5 | 1–30 | How long a code works |
| `identity.otp.resend_wait_seconds` | 60 | 0–3600 | Wait before another code |
| `identity.otp.max_codes_per_hour` | 5 | 1–50 | Codes per number per hour |
| `identity.otp.max_wrong_attempts` | 5 | 1–10 | Wrong guesses per code |

A change applies to new codes and new checks. A code already sent keeps the lifetime it was created with.

## Used by other business areas

- **`ICurrentUser`** (`FosolHat.Application.Common`, implemented by `HttpCurrentUser` in the Api project): `UserId` and `IsInRole(...)` of the caller. Inject it into a service to check that a record belongs to the caller. Don't use `HttpContext` in services.
- **`Roles`** (`FosolHat.Application.Common`): `Roles.Buyer`, `Roles.HubAgent`, `Roles.Driver`, `Roles.Ops`, `Roles.Admin`, `Roles.OpsOrAdmin`. Use them in `[Authorize(Roles = ...)]`. A test checks they match the `UserRole` enum.

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Identity/User.cs`, `UserRole.cs`, `OtpCode.cs`, `RefreshToken.cs`, `PhoneNumber.cs` | The business objects and rules |
| `FosolHat.Domain/Identity/Secrets.cs` | Random codes and tokens; SHA-256 hashing |
| `FosolHat.Application/Identity/IdentitySettings.cs`, `IdentityClaims.cs` | The `Identity` settings section; claim names in the token |
| `FosolHat.Application/Identity/IdentityRuntimeSettings.cs` | The OTP settings admins can change at runtime |
| `FosolHat.Application/Identity/Dtos/AuthDtos.cs`, `UserDtos.cs`, `BangladeshMobileNumberAttribute.cs` | API shapes with validation |
| `FosolHat.Application/Identity/Interfaces/I*Repository.cs`, `IIdentityUnitOfWork.cs` | Interfaces the services use for the database |
| `FosolHat.Application/Identity/Interfaces/ITokenService.cs`, `IOtpSender.cs` | Interfaces for creating tokens and sending codes |
| `FosolHat.Application/Identity/Services/IAuthService.cs`, `AuthService.cs` | Request and verify codes, refresh, logout |
| `FosolHat.Application/Identity/Services/IUserAdminService.cs`, `UserAdminService.cs` | List users, change role, block, unblock |
| `FosolHat.Infrastructure/Identity/IdentityDbContext.cs` | EF Core context for schema `identity`; also the unit of work |
| `FosolHat.Infrastructure/Identity/*Repository.cs`, `*Configuration.cs` | The EF Core queries; tables, indexes, versions |
| `FosolHat.Infrastructure/Identity/JwtTokenService.cs` | Creates signed access tokens |
| `FosolHat.Infrastructure/Identity/LogOtpSender.cs` | Writes codes to the log (development only) |
| `FosolHat.Infrastructure/DependencyInjection.cs` | Registers the above; checks the `Identity` settings at startup |
| `FosolHat.Api/Common/AuthenticationSetup.cs` | JWT validation on every request; the `auth` rate limit |
| `FosolHat.Api/Controllers/Identity/AuthController.cs` | `/auth/*` |
| `FosolHat.Api/Controllers/Identity/AdminUsersController.cs` | `/admin/users/*` (Admin only) |

Tests: `backend/tests/FosolHat.Domain.Tests/Identity/` (`PhoneNumberTests`, `OtpCodeTests`, `RefreshTokenTests`) and `backend/tests/FosolHat.Application.Tests/Identity/` (`AuthServiceTests`, `UserAdminServiceTests` with fake repositories; `RolesTests` keeps `Roles` and `UserRole` in sync).
## What's next

- **Real SMS sending** through the Notifications module (an `IOtpSender` that calls an SMS gateway). Until then, production can't start.
- **Organizations and memberships:** business accounts (restaurant, shop, household) with several staff users, `payment_terms`, `credit_limit`, `is_trusted`. `ICurrentUser` will then also give the organization id.
- **Hub scoping:** hub agents only see their own hub's data.
- **Cleanup job** (Hangfire): delete old `otp_codes` and expired `refresh_tokens`.
- **Deploying behind a proxy:** configure forwarded headers, or the per-IP limit sees every user as the proxy's IP.
