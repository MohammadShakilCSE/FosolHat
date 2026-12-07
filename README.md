# Fosol Hat

Farm-to-buyer marketplace for Bangladesh: village hubs, business buyers first, pre-orders and farm boxes.

- Architecture (business and system design): [docs/architecture.md](docs/architecture.md)
- Backend developer guide (setup, structure, how to add a feature): [docs/backend/README.md](docs/backend/README.md)
- Each backend module has its own `README.md` in `backend/src/FosolHat.Modules.<Name>/`

## Planned structure

```
backend/   ASP.NET Core API (modular monolith) + EF Core + PostgreSQL + Hangfire
apps/web   Next.js buyer website (Bangla + English)
apps/admin React (Vite) admin dashboard + field app for hub agents and drivers
packages/  Generated TypeScript API client
docs/      Architecture and design notes
```
