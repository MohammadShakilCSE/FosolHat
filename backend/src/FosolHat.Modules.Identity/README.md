# Identity module

**Status:** not started. The project exists and is wired into the API, but has no code yet. When you build it, replace the "Planned" sections with real documentation, following the [Catalog README](../FosolHat.Modules.Catalog/README.md) as the model.

## Purpose

Who someone is and what they may do: **phone + OTP login**, users, organizations (restaurants, shops, households), memberships, and roles.

## Planned scope

- **Login:** `POST /auth/otp/request` sends a one-time code by SMS; `POST /auth/otp/verify` returns a JWT access token and a refresh token; `POST /auth/refresh` renews them.
- **Roles:** `Buyer`, `BusinessAdmin`, `HubAgent`, `Driver`, `Ops`, `Admin`.
- **Organizations:** a business account can have several staff users (memberships). Each has `type` (`Restaurant`, `Shop`, `Household`), `payment_terms` (`Prepaid` or `Credit7`), `credit_limit` and `is_trusted`.
- **Scoping:** hub agents only see their own hub's data.
- **Tables (schema `identity`):** users, organizations, memberships, addresses, otp_codes.

## Depends on

- **Notifications**, to send the OTP SMS. Until it exists, log the code in Development.

## Other modules will need from it

- The **current user** (user id, organization id, roles) inside services, to check that a record belongs to the caller. Provide this as an interface (e.g. `ICurrentUser`), not by passing HTTP types into services.
- The roles used in `[Authorize(Roles = ...)]` on every controller.

More detail: [docs/architecture.md](../../../docs/architecture.md), sections 1, 3 and 8.
