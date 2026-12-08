# Fosol Hat

Farm-to-buyer marketplace for Bangladesh: village hubs, business buyers first, pre-orders and farm boxes.

- Architecture (business and system design): [docs/architecture.md](docs/architecture.md)
- Backend developer guide (setup, structure, how to add a feature): [docs/backend/README.md](docs/backend/README.md)
- Each business area (module) has its own page in [docs/modules/](docs/modules/)
- Admin app (run, structure, how to add a page): [apps/admin/README.md](apps/admin/README.md)
- Generated API client used by the frontends: [packages/api-client/README.md](packages/api-client/README.md)

## Structure

```
backend/   ASP.NET Core API (Clean Architecture) + EF Core + PostgreSQL
apps/web   Next.js buyer website (Bangla + English), not started
apps/admin React (Vite) + Ant Design admin app; field screens for hub agents and drivers later
packages/  api-client: TypeScript client generated from the API's OpenAPI description
docs/      Architecture and design notes
```

Frontend: `npm install` once in the repo root, then `npm run admin` (needs the API running).
