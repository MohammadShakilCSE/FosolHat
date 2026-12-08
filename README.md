# Fosol Hat

Farm-to-buyer marketplace for Bangladesh: village hubs, business buyers first, pre-orders and farm boxes.

- Architecture (business and system design): [docs/architecture.md](docs/architecture.md)
- Backend developer guide (setup, structure, how to add a feature): [docs/backend/README.md](docs/backend/README.md)
- Each business area (module) has its own page in [docs/modules/](docs/modules/)
- Buyer website (run, structure, languages, login): [apps/web/README.md](apps/web/README.md)
- Admin app (run, structure, how to add a page): [apps/admin/README.md](apps/admin/README.md)
- Generated API client used by the frontends: [packages/api-client/README.md](packages/api-client/README.md)

## Structure

```
backend/   ASP.NET Core API (Clean Architecture) + EF Core + PostgreSQL
apps/web   Next.js buyer website (English + Bangla): this week's cycles, produce list, login, account
apps/admin React (Vite) + Ant Design admin app; field screens for hub agents and drivers later
packages/  api-client: TypeScript client generated from the API's OpenAPI description
docs/      Architecture and design notes
```

Frontend: `npm install` once in the repo root, then `npm run web` (buyer website, http://localhost:3000) or `npm run admin` (http://localhost:5173). Both need the API running.
