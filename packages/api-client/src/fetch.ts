// The plain (fetch-only) client, for apps that don't use TanStack Query, such as the buyer website's server code.
// Import it as "@fosolhat/api-client/fetch".
import createFetchClient from "openapi-fetch";
import type { components, paths } from "./schema";

export type { components, paths };

/** Shortcut for a DTO type: Schema<"ProductDto">. */
export type Schema<Name extends keyof components["schemas"]> = components["schemas"][Name];

/** Creates a typed client: await client.GET("/catalog"), await client.POST("/auth/otp/request", { body }). */
export function createApiFetchClient(baseUrl: string) {
  return createFetchClient<paths>({ baseUrl });
}
