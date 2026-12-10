import { createApiClient, type Middleware } from "@fosolhat/api-client";
import { QueryClient } from "@tanstack/react-query";
import { getSession, saveSession } from "./auth/session";

// Refresh the access token this long before it expires, so a request never goes out with an expired one.
const refreshMarginMs = 30_000;

// If several requests notice an expiring token at once, they all wait for the SAME refresh.
// (A refresh token works only once: a second refresh with the same token would log the user out.)
let refreshInProgress: Promise<void> | null = null;

// The auth endpoints used before logging in: they get no token. (/auth/me and /auth/password/change do need one.)
const publicAuthPaths = [
  "/api/auth/login/start",
  "/api/auth/login",
  "/api/auth/otp/request",
  "/api/auth/password/set",
  "/api/auth/refresh",
  "/api/auth/logout",
];

function isAuthEndpoint(request: Request): boolean {
  return publicAuthPaths.includes(new URL(request.url).pathname);
}

async function refreshTokens(): Promise<void> {
  const session = getSession();
  if (session === null) {
    return;
  }

  const { data } = await fetchClient.POST("/auth/refresh", { body: { refreshToken: session.refreshToken } });

  // No data = the refresh token expired or was revoked (e.g. the user was blocked): log out.
  saveSession(data ?? null);
}

const authMiddleware: Middleware = {
  async onRequest({ request }) {
    if (isAuthEndpoint(request)) {
      return request;
    }

    const session = getSession();
    if (session === null) {
      return request;
    }

    const expiresAt = new Date(session.accessTokenExpiresAt).getTime();
    if (expiresAt - Date.now() < refreshMarginMs) {
      if (refreshInProgress === null) {
        refreshInProgress = refreshTokens().finally(() => {
          refreshInProgress = null;
        });
      }
      await refreshInProgress;
    }

    const freshSession = getSession();
    if (freshSession !== null) {
      request.headers.set("Authorization", `Bearer ${freshSession.accessToken}`);
    }
    return request;
  },

  async onResponse({ request, response }) {
    // 401 on a normal endpoint: the token is no longer accepted. Go back to the login page.
    if (response.status === 401 && !isAuthEndpoint(request)) {
      saveSession(null);
    }
    return response;
  },
};

export const { fetchClient, api } = createApiClient("/api", [authMiddleware]);

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      // Admin data changes rarely while a screen is open; don't refetch on every window focus.
      refetchOnWindowFocus: false,
      retry: 1,
    },
  },
});