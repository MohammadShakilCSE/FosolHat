import createMiddleware from "next-intl/middleware";
import type { NextRequest } from "next/server";
import { ACCESS_TOKEN_COOKIE, REFRESH_TOKEN_COOKIE, saveTokens } from "./auth/cookies";
import { refreshTokens } from "./auth/refresh";
import { routing } from "./i18n/routing";

// Picks the language from the URL (/ = English, /bn = Bangla) and sends /en/... to /... .
const handleLanguage = createMiddleware(routing);

/**
 * Runs before every page request.
 * 1. If the access token has expired but the user is still logged in (refresh cookie), get new tokens.
 *    Pages can't set cookies while rendering, so this is the one place where tokens are renewed.
 * 2. Hand the request to next-intl for the language.
 */
export default async function proxy(request: NextRequest) {
  const hasAccessToken = request.cookies.has(ACCESS_TOKEN_COOKIE);
  const refreshToken = request.cookies.get(REFRESH_TOKEN_COOKIE)?.value;

  if (hasAccessToken || refreshToken === undefined) {
    return handleLanguage(request);
  }

  const tokens = await refreshTokens(refreshToken);
  if (tokens === null) {
    return handleLanguage(request);
  }

  // Put the new tokens on the request too, so the page rendered for THIS request already sees them.
  request.cookies.set(ACCESS_TOKEN_COOKIE, tokens.accessToken);
  request.cookies.set(REFRESH_TOKEN_COOKIE, tokens.refreshToken);

  const response = handleLanguage(request);
  saveTokens(response.cookies, tokens);
  return response;
}

export const config = {
  // Every page, but not Next.js files (_next), files with an extension (favicon.ico, images) or /api.
  matcher: "/((?!api|_next|_vercel|.*\\..*).*)",
};
