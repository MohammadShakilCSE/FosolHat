# @fosolhat/api-client

The typed TypeScript client for the Fosol Hat API, shared by the frontends (`apps/admin`, `apps/web`).

- `openapi.json`: the API description, downloaded from the backend.
- `src/schema.ts`: TypeScript types **generated** from `openapi.json` by [openapi-typescript](https://openapi-ts.dev). Never edit it by hand.
- `src/index.ts`: `createApiClient(baseUrl, middleware)` returns
  - `fetchClient` ([openapi-fetch](https://openapi-ts.dev/openapi-fetch/)) for plain calls, and
  - `api` ([openapi-react-query](https://openapi-ts.dev/openapi-react-query/)) for TanStack Query hooks.
- `src/fetch.ts` (import `@fosolhat/api-client/fetch`): `createApiFetchClient(baseUrl)`, only the plain client. The buyer website uses it on the server, where TanStack Query isn't needed.

Paths, request bodies, query parameters and responses are all type-checked: a typo in a path or a missing field is a compile error.

## After changing the API

When a backend change adds or changes endpoints or DTOs:

1. Start the API (`dotnet run` in `backend/src/FosolHat.Api`, Development).
2. In the repo root: `npm run api-client:update`. This downloads `openapi.json` and regenerates `src/schema.ts`.
3. Commit both files with the backend change, so the frontends and the API never disagree.
4. `npm run build --workspace apps/admin` and `npm run build --workspace apps/web` show every place in the apps the change breaks.