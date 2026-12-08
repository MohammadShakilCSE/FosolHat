import type { Schema } from "@fosolhat/api-client/fetch";

// The login is kept in two httpOnly cookies. httpOnly means JavaScript in the browser can't read them,
// so a malicious script can't steal the tokens.
export const ACCESS_TOKEN_COOKIE = "fh_access";
export const REFRESH_TOKEN_COOKIE = "fh_refresh";

type AuthTokens = Schema<"AuthTokensDto">;

/** Something that can set cookies: cookies() in a server action, or response.cookies in proxy.ts. */
interface CookieWriter {
  set(name: string, value: string, options: CookieOptions): unknown;
}

interface CookieOptions {
  httpOnly: boolean;
  secure: boolean;
  sameSite: "lax";
  path: string;
  expires: Date;
}

/**
 * Saves new tokens after login or refresh. Each cookie expires when its token does,
 * so a missing access cookie simply means "the access token has expired, refresh it".
 */
export function saveTokens(cookieWriter: CookieWriter, tokens: AuthTokens) {
  cookieWriter.set(ACCESS_TOKEN_COOKIE, tokens.accessToken, cookieOptions(tokens.accessTokenExpiresAt));
  cookieWriter.set(REFRESH_TOKEN_COOKIE, tokens.refreshToken, cookieOptions(tokens.refreshTokenExpiresAt));
}

function cookieOptions(expiresAt: string): CookieOptions {
  return {
    httpOnly: true,
    // Only over HTTPS in production. Local development runs on plain http://localhost.
    secure: process.env.NODE_ENV === "production",
    sameSite: "lax",
    path: "/",
    expires: new Date(expiresAt),
  };
}
