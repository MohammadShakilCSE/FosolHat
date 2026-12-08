// The typed API client shared by the frontends. The types in schema.ts are GENERATED from the backend's
// OpenAPI description: never edit schema.ts by hand; run "npm run api-client:update" in the repo root.
import createFetchClient, { type Middleware } from "openapi-fetch";
import createQueryClient from "openapi-react-query";
import type { components, paths } from "./schema";

export type { components, paths };
export type { Middleware };

/** Shortcut for a DTO type: Schema<"ProductDto">. */
export type Schema<Name extends keyof components["schemas"]> = components["schemas"][Name];

/**
 * Creates the client for one app.
 * fetchClient: plain calls, e.g. await fetchClient.POST("/auth/otp/request", { body }).
 * api: TanStack Query hooks, e.g. api.useQuery("get", "/admin/products").
 */
export function createApiClient(baseUrl: string, middleware: Middleware[] = []) {
  const fetchClient = createFetchClient<paths>({ baseUrl });

  for (const item of middleware) {
    fetchClient.use(item);
  }

  const api = createQueryClient(fetchClient);
  return { fetchClient, api };
}