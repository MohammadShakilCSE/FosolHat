# Fosol Hat

Farm-to-buyer marketplace for Bangladesh: village hubs, business buyers first, pre-orders and farm boxes.

- Architecture: [docs/architecture.md](docs/architecture.md)

## Planned structure

```
backend/   ASP.NET Core API (modular monolith) + EF Core + PostgreSQL + Hangfire
apps/web   Next.js buyer website (Bangla + English)
apps/admin React (Vite) admin dashboard + field app for hub agents and drivers
packages/  Generated TypeScript API client
docs/      Architecture and design notes
```
