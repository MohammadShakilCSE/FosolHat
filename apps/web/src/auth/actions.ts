"use server";

// Server actions: functions the login form and the "Log out" button call. They run on the server,
// so they can talk to the API and set the httpOnly login cookies.
import { hasLocale } from "next-intl";
import { cookies } from "next/headers";
import { redirect } from "@/i18n/navigation";
import { routing } from "@/i18n/routing";
import { apiClient, bearer } from "@/lib/api";
import { toEnglishDigits } from "@/lib/digits";
import { ACCESS_TOKEN_COOKIE, REFRESH_TOKEN_COOKIE, saveTokens } from "./cookies";

export interface CodeStepResult {
  /** null when it worked; otherwise a key in messages "Errors", e.g. "auth.invalid_credentials". */
  errorCode: string | null;
  /** false when the API doesn't need an SMS code (switched off in its settings). */
  codeRequired: boolean;
}

/** Login step 1: the API checks the password, then sends an SMS code (when codes are switched on). */
export async function startLogin(phoneNumber: string, password: string): Promise<CodeStepResult> {
  try {
    const { data, error } = await apiClient.POST("/auth/login/start", {
      body: { phoneNumber: toEnglishDigits(phoneNumber), password },
    });

    if (error) {
      return { errorCode: getErrorCode(error), codeRequired: true };
    }

    return { errorCode: null, codeRequired: data.otpRequired };
  } catch {
    return { errorCode: "network", codeRequired: true };
  }
}

/** Login step 2: password and code → the tokens go into cookies and the account page opens. */
export async function logIn(
  locale: string,
  phoneNumber: string,
  password: string,
  code: string | null,
): Promise<{ errorCode: string }> {
  let tokens;

  try {
    const { data, error } = await apiClient.POST("/auth/login", {
      body: { phoneNumber: toEnglishDigits(phoneNumber), password, code: code === null ? null : toEnglishDigits(code) },
    });

    if (error) {
      return { errorCode: getErrorCode(error) };
    }

    tokens = data;
  } catch {
    return { errorCode: "network" };
  }

  saveTokens(await cookies(), tokens);

  // redirect() works by throwing, so it must stay outside the try/catch above.
  return redirect({ href: "/account", locale: hasLocale(routing.locales, locale) ? locale : routing.defaultLocale });
}

/**
 * Setting a password, step 1: the API sends an SMS code to prove the number is yours (always, even while login codes
 * are switched off). Returns an error code, or null when the code was sent.
 */
export async function requestCode(phoneNumber: string): Promise<string | null> {
  try {
    const { error } = await apiClient.POST("/auth/otp/request", {
      body: { phoneNumber: toEnglishDigits(phoneNumber) },
    });

    return error ? getErrorCode(error) : null;
  } catch {
    return "network";
  }
}

/**
 * Setting a password, step 2: code and new password → logged in. Works for a new account, an account without a
 * password, and a forgotten password.
 */
export async function setPassword(
  locale: string,
  phoneNumber: string,
  code: string,
  newPassword: string,
): Promise<{ errorCode: string }> {
  let tokens;

  try {
    const { data, error } = await apiClient.POST("/auth/password/set", {
      body: { phoneNumber: toEnglishDigits(phoneNumber), code: toEnglishDigits(code), newPassword },
    });

    if (error) {
      return { errorCode: getErrorCode(error) };
    }

    tokens = data;
  } catch {
    return { errorCode: "network" };
  }

  saveTokens(await cookies(), tokens);

  return redirect({ href: "/account", locale: hasLocale(routing.locales, locale) ? locale : routing.defaultLocale });
}

/**
 * Changes the password of the logged-in user. The API logs out every other device and returns new tokens for this
 * one, which replace the cookies. Returns an error code, or null when it worked.
 */
export async function changePassword(currentPassword: string, newPassword: string): Promise<string | null> {
  const cookieStore = await cookies();
  const accessToken = cookieStore.get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return "session_expired";
  }

  try {
    const { data, error, response } = await apiClient.POST("/auth/password/change", {
      body: { currentPassword, newPassword },
      headers: bearer(accessToken),
    });

    if (data === undefined) {
      return response.status === 401 ? "session_expired" : getErrorCode(error ?? {});
    }

    saveTokens(cookieStore, data);
    return null;
  } catch {
    return "network";
  }
}

/** Logs out: the API forgets the refresh token, and the browser forgets both cookies. */
export async function logOut(locale: string) {
  const cookieStore = await cookies();
  const refreshToken = cookieStore.get(REFRESH_TOKEN_COOKIE)?.value;

  if (refreshToken !== undefined) {
    try {
      await apiClient.POST("/auth/logout", { body: { refreshToken } });
    } catch {
      // The API can't be reached. The cookies are deleted below anyway, so the user is logged out of this browser.
    }
  }

  cookieStore.delete(ACCESS_TOKEN_COOKIE);
  cookieStore.delete(REFRESH_TOKEN_COOKIE);

  return redirect({ href: "/", locale: hasLocale(routing.locales, locale) ? locale : routing.defaultLocale });
}

// The API answers errors with ProblemDetails: "title" is a stable code such as "otp.expired".
// The website shows its own English or Bangla text for that code (messages/*.json, "Errors").
function getErrorCode(error: { title?: string | null; errors?: unknown }): string {
  if (error.errors) {
    return "invalid_input";
  }

  return error.title ?? "unknown";
}
