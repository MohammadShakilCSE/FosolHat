# Identity module

**Status:** login (phone number + password, plus an SMS code while OTP is on), tokens, roles, admin user management and buyer organizations (businesses and households with staff) are done. Payment terms (prepaid or credit) are kept by [Money](money.md).

## What it does

Identity answers two questions for the whole API: **who is calling** and **what may they do**.

- **Login with phone number and password**, plus a 6-digit SMS code while OTP is switched on (always in production; see below). A new account, a first password for an older account, and a forgotten password all go the same way: prove the number with an SMS code (**always required**, even while login codes are off), then choose a password. Logged-in users can **change their password** with the current one. Too many wrong passwords lock the account for a while.
- **Tokens.** After login the app gets a short-lived **access token** (JWT, 15 minutes) for API calls and a long-lived **refresh token** (30 days) to get new access tokens without logging in again.
- **Roles.** Every user has one role: `Buyer`, `HubAgent`, `Driver`, `Ops` or `Admin`. Controllers check it with `[Authorize(Roles = Roles.X)]`.
  A role doesn't say *which* records someone may touch; the services check that. **Hub agents** work at one hub and only see and change their hub's farmers, allocations, weighings and deliveries ([Supply](supply.md), [Fulfillment](fulfillment.md): `*.not_in_your_hub`, `field.no_hub`). **Drivers** only handle the deliveries assigned to them (`delivery.not_yours`). **Buyers** only see their organization's orders, wallet and invoices.
- **Admin user management.** Admins list users, change roles, and block or unblock accounts.
- **Organizations.** A buyer sets up their business or household (restaurant, shop or household) with a delivery address. They become its **owner** and can **invite staff** by phone number; the invited person joins only by accepting after they log in, and staff can leave. Orders belong to the organization, so every member sees and changes the same weekly order. Ops decide which **market's prices** (Dhaka or HubLocal) each organization orders at.

**Who uses it:** every app (buyer website, hub agent app, driver app, admin app). Other modules never call Identity's services or tables. They get the caller through `ICurrentUser` and protect endpoints with the `Roles` constants (both in `FosolHat.Application.Common`).

## How login works

```
App                                   API
 │ POST /auth/login/start {phone, password} →  checks the password, then creates a code and sends it by SMS
 │ ← 202 {otpRequired: true, expiresInSeconds: 300, resendAfterSeconds: 60}
 │ POST /auth/login {phone, password, code} →  checks the password again and the code
 │ ← 200 {accessToken, refreshToken, user}
 │
 │ New account, no password yet, or forgot it:
 │ POST /auth/otp/request {phone}    →  sends a code
 │ POST /auth/password/set {phone, code, newPassword} →  checks the code, creates the user if new,
 │ ← 200 {accessToken, ...}              sets the password, logs out the user's other devices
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
- `/auth/login/start` sends nothing and answers `{ "otpRequired": false, ... }`. The app skips the code screen.
- `/auth/login` needs only the phone number and **password** (the password is always required).
- Every such login is logged as a warning: `User <id> logged in WITHOUT an SMS code`.
- **Setting a password is not affected:** `/auth/otp/request` always sends a code and `/auth/password/set` always requires it. Otherwise anyone could set a new password for any number and take over the account.

**Safety lock:** this only works on servers where `Identity:AllowLoginWithoutOtp` is `true` in appsettings (Development). Everywhere else the code is always required, whatever the setting says, so one wrong click in the admin app cannot open every account in production.

### Admin in Development

The number `01700000000` becomes **Admin** when its account is created (its first password) (setting `Identity:AdminPhoneNumbers` in `appsettings.Development.json`), so you can try the admin endpoints locally. In Scalar, paste the `accessToken` into the **Authentication → Bearer** box.

## Entities and rules

### User (`Domain/Identity/User.cs`)

| Field | Type | Notes |
|---|---|---|
| `Id` | Guid | Created in C#. The `sub` claim in the access token |
| `PhoneNumber` | text, max 20 | Always `+8801XXXXXXXXX`, **unique** |
| `Role` | `Buyer`, `HubAgent`, `Driver`, `Ops`, `Admin` | Stored and sent as text |
| `IsActive` | bool | False = blocked by an admin |
| `CreatedAt` | time | First login |
| `LastLoginAt` | time, nullable | Last login or password change (refresh does not count) |
| `PasswordHash` | text, max 200, nullable | PBKDF2-SHA256, 600,000 iterations, random salt: `pbkdf2-sha256$iterations$salt$hash` (`Domain/Identity/Passwords.cs`). Null = no password yet (accounts from before passwords) |
| `PasswordChangedAt` | time, nullable | When the password was last set |
| `FailedPasswordAttempts` | int | Wrong passwords in a row |
| `LockedUntil` | time, nullable | Password login is refused until then |

**Rules:**
- **Phone numbers are normalized** (`Domain/Common/PhoneNumber.cs`, shared because Supply stores farmers' numbers too): `01712345678`, `8801712345678` and `+880 1712-345678` are the same user. Only Bangladeshi mobile numbers (`013`–`019`) are accepted.
- A new user is a **Buyer**, unless their number is in `Identity:AdminPhoneNumbers` (then **Admin**). The setting only matters on first login; afterwards roles change through `/admin/users`.
- **Passwords:** 8 to 128 characters (`password.invalid_length`). Only the hash is kept; passwords are never logged.
- **Same answer for every login failure:** a wrong password, an unknown number and an account without a password all get `auth.invalid_credentials`, and take about as long (a dummy hash is checked), so nobody can find out which numbers have an account. The message points to "set a password".
- **Lock-out:** after 5 wrong passwords in a row the account is locked for 15 minutes (`password.locked`, 429), even for the right password. Setting a new password by SMS lifts the lock. Both numbers are runtime settings. Wrong passwords sent at the same moment can't share one counter value: the `users` row has a version (`xmin`), so only one save wins and the others get `request.conflict` (409) without an answer about the password.
- **Changing the password** (`/auth/password/change`, logged in) needs the current one; a wrong one is `password.wrong_current` (409) and counts towards the lock-out.
- **Setting or changing a password logs out every other device** (all refresh tokens revoked): if someone knew the old password, they are out.
- **Users are never deleted**, because orders and payments will point to them. Block them instead.
- A blocked user cannot log in or refresh (`user.deactivated`). Blocking also revokes all their refresh tokens.
- **Blocking and role changes take effect at once.** Every request checks the access token's user as they are now (`IAuthService.IsAccessTokenUserCurrentAsync`, called from `AuthenticationSetup`): the user must exist, be active and still have the role written in the token. Otherwise the request gets 401, even though the 15-minute token hasn't run out, and the apps treat it as logged out (the admin app goes back to the login page, the website says the session expired). A blocked user can't log in again; a user whose role changed logs in and gets a token with the new role. This costs one lookup of the user by id per request.
- An admin cannot change their own role or block themselves (`user.cannot_change_self`), so nobody locks themselves out by accident.
- A role change takes effect at the user's **next refresh** (within 15 minutes), because the role is stored inside the access token.

### OtpCode (`Domain/Identity/OtpCode.cs`)

| Field | Type | Notes |
|---|---|---|
| `PhoneNumber` | text, max 20 | Normalized |
| `CodeHash` | text, 64 | SHA-256 of `phone:code`. **The code itself is never stored** |
| `CreatedAt`, `ExpiresAt` | time | Valid for **5 minutes** |
| `FailedAttempts` | int | Wrong guesses so far |
| `UsedAt` | time, nullable | Set when the code is used (login or setting a password) |

**Rules** (the numbers are defaults; admins can change them at runtime, see [Runtime settings](#runtime-settings)):
- Only the **latest** code for a number counts. Asking for a new code makes the previous one useless.
- **Resend wait:** 60 seconds between codes for the same number (`otp.too_soon`).
- **Hourly limit:** at most 5 codes per number per hour (`otp.too_many_requests`). This keeps SMS costs down and stops someone flooding a phone.
- **SMS budget for all numbers:** at most 500 codes per hour to all numbers together before `POST /auth/otp/request` (sign-up, forgotten password) answers `otp.busy` (429) for a while, with a warning in the log. Without it, someone could ask codes for thousands of different numbers and run up the SMS bill. Logging in with a password still sends its code, so using up the budget never stops people logging in.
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
- **Reuse detection:** if a revoked token is used again, someone probably copied it. Identity then revokes **all** of the user's refresh tokens (logged out on every device) and returns `token.revoked`. The real user logs in again.
- Logout is idempotent: unknown or already revoked tokens still return 204.

### Organization (`Domain/Identity/Organization.cs`) and OrganizationMember (`OrganizationMember.cs`)

| Field | Type | Notes |
|---|---|---|
| `Name` | text, 2–150 | Business or household name |
| `Type` | `Restaurant`, `Shop`, `Household` | |
| `ContactPhone` | text, max 20 | Phone for deliveries, normalized like login numbers |
| `DeliveryAddress` | text, 5–500 | |
| `Area` | text, 2–100 | Neighbourhood, e.g. "Gulshan"; for planning delivery runs |
| `Market` | `Dhaka`, `HubLocal` | Whose prices it orders at. **Dhaka for every new organization; only ops change it.** The `Market` enum is shared with Catalog, so it lives in `Domain/Common` |
| `Members` | `UserId`, `Role` (`Owner`/`Staff`), `AddedAt` | Exactly one owner |
| `Invitations` | `PhoneNumber`, `InvitedAt` | Waiting invitations; removed when accepted, declined or cancelled. At most 20 |

Rules:

- **A user belongs to at most one organization**: enforced by a unique index on `organization_members.user_id`. Creating a second one, or accepting an invitation while in one, gives `organization.already_member`.
- The creator is the **owner**. Only the owner edits the details, invites and removes staff (`organization.not_owner`). The owner can't be removed (`organization.cannot_remove_owner`) and can't leave (`organization.owner_cannot_leave`); staff can leave.
- **Staff join by invitation, never without consent.** The owner invites a phone number; no account is created and nothing is looked up, so the answer never tells the owner whether the number has an account, is in another business, or belongs to the Fosol Hat team. The invited person sees the invitation after logging in with that number (`GET /organizations/invitations`) and accepts or declines. Only the user logged in with the invited number can see or answer it; for anyone else it is `organization.invitation_not_found` (404). Team accounts can't accept, since the endpoints are for buyers only. One waiting invitation per number per organization (`organization.already_invited`), at most 20 at once (`organization.too_many_invitations`). (This replaced "add staff by phone", which put people into an organization without asking them; found in the pre-launch security review.)
- **Default delivery slot:** households get `Afternoon` (2–8 pm), restaurants and shops `Morning` (6–10 am) (`Organization.DefaultDeliverySlotFor`). New orders start with it; buyers change it per order. `IOrganizationLookup` gives it to Ordering as `DefaultDeliverySlot`.
- **Market changes** apply to orders started afterwards. An order already started this week keeps the market it began with (see [Ordering](ordering.md)).
- The `organizations` row has a version (`xmin`). If the owner and an admin save at the same moment, the second save gets `request.conflict`.

## API

| Method | Path | Who | What it does | Success | Errors |
|---|---|---|---|---|---|
| POST | `/auth/login/start` | anyone | Check phone + password, send the SMS code | 202 | 400, 401, 403, 429, 503 |
| POST | `/auth/login` | anyone | Phone + password + code → tokens | 200 | 400, 401, 403, 409, 429 |
| POST | `/auth/otp/request` | anyone | Send a code for setting a password (always sent) | 202 | 400, 429, 503 |
| POST | `/auth/password/set` | anyone | Code (required) + new password → tokens; creates the account for a new number | 200 | 400, 401, 403, 409 |
| POST | `/auth/password/change` | logged in | Current + new password → new tokens; other devices logged out | 200 | 400, 401, 409, 429 |
| POST | `/auth/refresh` | anyone with a refresh token | New token pair | 200 | 400, 401, 403, 409 |
| POST | `/auth/logout` | anyone with a refresh token | Revoke the refresh token | 204 | 400 |
| GET | `/auth/me` | logged in | The current user | 200 | 401 |
| GET | `/admin/users?role=` | Admin | List users, newest first | 200 | 401, 403 |
| GET | `/admin/users/{id}` | Admin | One user | 200 | 401, 403, 404 |
| PUT | `/admin/users/{id}/role` | Admin | Change role | 200 | 400, 401, 403, 404, 409 |
| POST | `/admin/users/{id}/deactivate` | Admin | Block + revoke refresh tokens | 204 | 401, 403, 404, 409 |
| POST | `/admin/users/{id}/activate` | Admin | Unblock | 204 | 401, 403, 404 |
| GET | `/organizations/mine` | Buyer | The caller's organization with members, `myRole` and (owner only) waiting `invitations` | 200 | 401, 403, 404 |
| POST | `/organizations` | Buyer | Create one; the caller becomes owner | 201 | 400, 401, 403, 409 |
| PUT | `/organizations/mine` | Buyer (owner) | Change name, type, contact phone, address, area | 200 | 400, 401, 403, 404, 409 |
| POST | `/organizations/mine/invitations` | Buyer (owner) | Invite staff by `phoneNumber`; returns the organization with `invitations` | 200 | 400, 401, 403, 404, 409 |
| DELETE | `/organizations/mine/invitations/{invitationId}` | Buyer (owner) | Cancel an invitation | 200 | 401, 403, 404, 409 |
| POST | `/organizations/mine/leave` | Buyer (staff) | Leave the organization | 204 | 401, 403, 404, 409 |
| GET | `/organizations/invitations` | Buyer | Invitations waiting for the caller's phone number: organization name, type, area | 200 | 401, 403 |
| POST | `/organizations/invitations/{invitationId}/accept` | Buyer | Join as staff | 200 | 401, 403, 404, 409 |
| POST | `/organizations/invitations/{invitationId}/decline` | Buyer | Say no; the invitation is removed | 204 | 401, 403, 404, 409 |
| DELETE | `/organizations/mine/members/{userId}` | Buyer (owner) | Remove staff | 200 | 401, 403, 404, 409 |
| GET | `/admin/organizations` | Ops, Admin | List, newest first (max 500) | 200 | 401, 403 |
| GET | `/admin/organizations/{id}` | Ops, Admin | One organization with members | 200 | 401, 403, 404 |
| PUT | `/admin/organizations/{id}` | Ops, Admin | Correct the details | 200 | 400, 401, 403, 404, 409 |
| PUT | `/admin/organizations/{id}/market` | Ops, Admin | `{ "market": "HubLocal" }` | 200 | 400, 401, 403, 404, 409 |

**Rate limit:** the `/auth/*` endpoints except `/auth/me` allow **20 requests per minute per IP address** (429 when exceeded). This is on top of the per-number limits above.

**401 vs 403:** 401 = we don't know who you are (no token, expired, wrong code). 403 = we know who you are, but you may not do this (wrong role, blocked account).

**Example: log in**

```http
POST /auth/login
Content-Type: application/json

{ "phoneNumber": "01712345678", "password": "green-mango-42", "code": "042917" }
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
| `otp.code_required` | 400 | `/auth/login` without `code` while OTP is required (`/auth/password/set` without `code` is a validation error) |
| `auth.invalid_credentials` | 401 | Wrong phone number or password, or the account has no password yet |
| `password.wrong_current` | 409 | Changing the password with a wrong current one |
| `password.locked` | 429 | Too many wrong passwords: locked for 15 minutes, or set a new password by SMS |
| `password.invalid_length` | 409 | New password shorter than 8 or longer than 128 characters (the request validation normally catches this as 400) |
| `otp.too_soon` | 429 | A code was sent less than 60 seconds ago |
| `otp.too_many_requests` | 429 | 5 codes were sent to this number in the last hour |
| `otp.busy` | 429 | The hourly SMS budget for all numbers is used up (`POST /auth/otp/request` only) |
| `otp.sms_failed` | 503 | The SMS gateway refused the code or couldn't be reached (logged as an error for ops). The code is already saved, so the user can ask again after the 60-second wait |
| `otp.invalid` | 401 | Wrong code, already used, or no code was requested |
| `otp.expired` | 401 | The code is older than 5 minutes |
| `otp.too_many_attempts` | 401 | 5 wrong guesses; ask for a new code |
| `token.invalid` | 401 | Unknown refresh token |
| `token.expired` | 401 | The refresh token is older than 30 days |
| `token.revoked` | 401 | The refresh token was already used or logged out. All of the user's sessions are now revoked |
| `user.deactivated` | 403 | The account is blocked |
| `user.not_found` | 404 | No user with this id |
| `user.cannot_change_self` | 409 | Admins can't change their own role or block themselves |
| `request.conflict` | 409 | The same code, token or account was used twice at the same moment; try again |
| `phone.invalid` | 400 | Not a Bangladeshi mobile number (only when a service is called without the controller's validation) |
| `organization.none` | 404 | The caller hasn't set up an organization yet (`/organizations/mine`) |
| `organization.not_found` | 404 | No organization with this id (admin) |
| `organization.not_owner` | 403 | Only the owner may change the organization or its staff |
| `organization.already_member` | 409 | The caller already belongs to an organization, or the person is already a member |
| `organization.not_member` | 409 | Removing someone who isn't a member |
| `organization.already_invited` | 409 | This number already has a waiting invitation from the organization |
| `organization.too_many_invitations` | 409 | 20 invitations are already waiting |
| `organization.invitation_not_found` | 404 / 409 | The invitation was cancelled or answered, or is for another number (404 to the invited side, 409 when the owner cancels) |
| `organization.owner_cannot_leave` | 409 | The owner tried to leave |
| `organization.cannot_remove_owner` | 409 | Removing the owner |
| *(validation)* | 400 | Phone number or code format, missing refresh token, unknown role |
| *(no body)* | 429 | More than 20 requests per minute from this IP |

## Database

Schema **`identity`**. Migrations are in `FosolHat.Infrastructure/Identity/Migrations/`, and the history table is `identity.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `identity.users` | `id`, `phone_number`, `role`, `is_active`, `created_at`, `last_login_at`, `password_hash`, `password_changed_at`, `failed_password_attempts`, `locked_until`, `xmin` (row version) | PK `id`; **unique** `phone_number` |
| `identity.otp_codes` | `id`, `phone_number`, `code_hash`, `created_at`, `expires_at`, `failed_attempts`, `used_at` | PK `id`; index (`phone_number`, `created_at`); version = PostgreSQL's hidden `xmin` column |
| `identity.refresh_tokens` | `id`, `user_id`, `token_hash`, `created_at`, `expires_at`, `revoked_at` | PK `id`; **unique** `token_hash`; FK `user_id → users.id` (restrict); version = `xmin` |
| `identity.organizations` | `id`, `name`, `type`, `contact_phone`, `delivery_address`, `area`, `market`, `created_at`, `updated_at` | PK `id`; version = `xmin` |
| `identity.organization_invitations` | `id`, `organization_id`, `phone_number`, `invited_at` | PK `id`; FK `organization_id → organizations.id` (cascade); **unique** (`phone_number`, `organization_id`) |
| `identity.organization_members` | `id`, `organization_id`, `user_id`, `role`, `added_at` | PK `id`; FK `organization_id → organizations.id` (cascade); FK `user_id → users.id` (restrict); **unique** `user_id` (one organization per user) |

**Cleanup job.** `IdentityCleanupBackgroundService` runs `IIdentityCleanupService.CleanUpAsync` at startup and then every hour:

- `otp_codes` created **more than a day ago** are deleted. The hourly limit on codes only looks at the last hour, so nothing still needs them.
- `refresh_tokens` that **expired more than 7 days ago** are deleted, used or not. A used token that comes back logs the user out everywhere (someone may have stolen it); keeping tokens a week after they expire keeps that check working for a while.

Each run is one `DELETE` per table (`ExecuteDeleteAsync`), outside the unit of work, and logs how many rows it deleted (counts only, never phone numbers). A failed run is logged and the next one catches up. The two periods are constants in `IdentityCleanupService` (`OtpCodeRetention`, `RefreshTokenRetention`).

## Settings

Section `Identity` in `appsettings.json`. **The API refuses to start** when the signing key is missing, or when codes are neither logged (`LogOtpCodesInsteadOfSending`) nor sent through an SMS gateway (`Sms:Provider` other than `Log`, see [notifications.md](notifications.md#the-sms-gateway)).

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
| `identity.otp.enabled` | `true` | true/false | Require an SMS code at login (off only works with `AllowLoginWithoutOtp`). Setting a password always needs the code |
| `identity.otp.lifetime_minutes` | 5 | 1–30 | How long a code works |
| `identity.otp.resend_wait_seconds` | 60 | 0–3600 | Wait before another code |
| `identity.otp.max_codes_per_hour` | 5 | 1–50 | Codes per number per hour |
| `identity.otp.max_codes_per_hour_all_numbers` | 500 | 10–100,000 | Codes per hour to all numbers together before `POST /auth/otp/request` stops (`otp.busy`); login is never stopped |
| `identity.otp.max_wrong_attempts` | 5 | 1–10 | Wrong guesses per code |
| `identity.password.max_wrong_attempts` | 5 | 3–20 | Wrong passwords in a row before the account is locked |
| `identity.password.lockout_minutes` | 15 | 1–1440 | How long the lock lasts |

A change applies to new codes and new checks. A code already sent keeps the lifetime it was created with.

## Used by other business areas

- **`ICurrentUser`** (`FosolHat.Application.Common`, implemented by `HttpCurrentUser` in the Api project): `UserId` and `IsInRole(...)` of the caller. Inject it into a service to check that a record belongs to the caller. Don't use `HttpContext` in services.
- **`IOrganizationLookup`** (`FosolHat.Application.Common`, implemented by `Infrastructure/Identity/OrganizationLookup.cs`): the organization a user belongs to (id, name, market, contact phone, delivery address, area), and organizations by id. Ordering uses it to decide whose order it is and at which prices; Fulfillment copies the address into deliveries.
- **`IUserLookup`** (`FosolHat.Application.Common`, implemented by `Infrastructure/Identity/UserLookup.cs`): a user by phone number, users by id (id, phone, role, active), and the active users with a role. Supply uses it to add hub agents and show their numbers; Fulfillment to list and check drivers.
- **`Roles`** (`FosolHat.Application.Common`): `Roles.Buyer`, `Roles.HubAgent`, `Roles.Driver`, `Roles.Ops`, `Roles.Admin`, `Roles.OpsOrAdmin`. Use them in `[Authorize(Roles = ...)]`. A test checks they match the `UserRole` enum.

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Identity/User.cs`, `UserRole.cs`, `OtpCode.cs`, `RefreshToken.cs`, `PasswordCheckResult.cs` | The business objects and rules |
| `FosolHat.Domain/Common/PhoneNumber.cs`, `FosolHat.Application/Common/BangladeshMobileNumberAttribute.cs` | Phone number normalizing and validation, shared with other areas |
| `FosolHat.Domain/Identity/Secrets.cs`, `Passwords.cs` | Random codes and tokens; SHA-256 hashing; password hashing (PBKDF2) |
| `FosolHat.Application/Identity/Services/IIdentityCleanupService.cs`, `IdentityCleanupService.cs`, `FosolHat.Infrastructure/Identity/IdentityCleanupBackgroundService.cs` | The hourly cleanup of old login codes and refresh tokens |
| `FosolHat.Domain/Identity/Organization.cs`, `OrganizationMember.cs`, `OrganizationInvitation.cs`, `OrganizationType.cs`, `OrganizationRole.cs` | Buyer organizations and their members |
| `FosolHat.Application/Identity/Dtos/OrganizationDtos.cs` | Organization shapes with validation |
| `FosolHat.Application/Identity/Services/IOrganizationService.cs`, `OrganizationService.cs` | The buyer's own organization: create, edit, invite and remove staff, accept or decline invitations, leave |
| `FosolHat.Application/Identity/Services/IOrganizationAdminService.cs`, `OrganizationAdminService.cs` | Ops: list, view, edit, change market |
| `FosolHat.Application/Common/IOrganizationLookup.cs`, `FosolHat.Infrastructure/Identity/OrganizationLookup.cs` | How other areas read organizations |
| `FosolHat.Application/Common/IUserLookup.cs`, `FosolHat.Infrastructure/Identity/UserLookup.cs` | How other areas read users |
| `FosolHat.Api/Controllers/Identity/OrganizationsController.cs`, `AdminOrganizationsController.cs` | `/organizations/*`, `/admin/organizations/*` |
| `FosolHat.Application/Identity/IdentitySettings.cs`, `IdentityClaims.cs` | The `Identity` settings section; claim names in the token |
| `FosolHat.Application/Identity/IdentityRuntimeSettings.cs` | The OTP and password settings admins can change at runtime |
| `FosolHat.Application/Identity/Dtos/AuthDtos.cs`, `UserDtos.cs` | API shapes with validation |
| `FosolHat.Application/Identity/Interfaces/I*Repository.cs`, `IIdentityUnitOfWork.cs` | Interfaces the services use for the database |
| `FosolHat.Application/Identity/Interfaces/ITokenService.cs`, `IOtpSender.cs` | Interfaces for creating tokens and sending codes |
| `FosolHat.Application/Identity/Services/IAuthService.cs`, `AuthService.cs` | Request and verify codes, refresh, logout |
| `FosolHat.Application/Identity/Services/IUserAdminService.cs`, `UserAdminService.cs` | List users, change role, block, unblock |
| `FosolHat.Infrastructure/Identity/IdentityDbContext.cs` | EF Core context for schema `identity`; also the unit of work |
| `FosolHat.Infrastructure/Identity/*Repository.cs`, `*Configuration.cs` | The EF Core queries; tables, indexes, versions |
| `FosolHat.Infrastructure/Identity/JwtTokenService.cs` | Creates signed access tokens |
| `FosolHat.Infrastructure/Identity/LogOtpSender.cs` | Writes codes to the log (development only) |
| `FosolHat.Infrastructure/Common/Sms/SmsOtpSender.cs` | Sends codes through the SMS gateway (the text is Bangla: "ফসল হাট লগইন কোড: 123456 …") |
| `FosolHat.Infrastructure/DependencyInjection.cs` | Registers the above; checks the `Identity` settings at startup |
| `FosolHat.Api/Common/AuthenticationSetup.cs` | JWT validation on every request; the `auth` rate limit |
| `FosolHat.Api/Controllers/Identity/AuthController.cs` | `/auth/*` |
| `FosolHat.Api/Controllers/Identity/AdminUsersController.cs` | `/admin/users/*` (Admin only) |

Tests: `backend/tests/FosolHat.Domain.Tests/Identity/` (`PhoneNumberTests`, `OtpCodeTests`, `RefreshTokenTests`, `OrganizationTests`) and `backend/tests/FosolHat.Application.Tests/Identity/` (`AuthServiceTests`, `UserAdminServiceTests`, `OrganizationServiceTests`, `IdentityCleanupServiceTests` with fake repositories; `RolesTests` keeps `Roles` and `UserRole` in sync).
## What's next


- **More than one organization per user** (e.g. a chef who orders for two restaurants) would need a way to pick the active organization; today a user belongs to one.
- **Deploying behind a proxy:** configure forwarded headers, or the per-IP limit sees every user as the proxy's IP.
