import type { Schema } from "@fosolhat/api-client/fetch";
import { apiClient } from "@/lib/api";

type AuthTokens = Schema<"AuthTokensDto">;

// Each refresh token works only once: if the API sees a used token again, it logs the user out everywhere.
// A page load can send several requests at the same moment (the page, prefetches), all with the same old token.
// So we remember each refresh for 30 seconds and give every request with that token the same new tokens.
// (This works because the website runs as one server process. With several, it would need a shared store.)
const recentRefreshes = new Map<string, Promise<AuthTokens | null>>();

/** Exchanges a refresh token for new tokens. Returns null if the token is expired or revoked. */
export function refreshTokens(refreshToken: string): Promise<AuthTokens | null> {
  const existing = recentRefreshes.get(refreshToken);
  if (existing) {
    return existing;
  }

  const refresh = callRefreshEndpoint(refreshToken);
  recentRefreshes.set(refreshToken, refresh);
  setTimeout(() => recentRefreshes.delete(refreshToken), 30_000);

  return refresh;
}

async function callRefreshEndpoint(refreshToken: string): Promise<AuthTokens | null> {
  try {
    const { data } = await apiClient.POST("/auth/refresh", { body: { refreshToken } });
    return data ?? null;
  } catch {
    // The API can't be reached. Treat the user as logged out for this request; the cookie stays for the next try.
    return null;
  }
}
