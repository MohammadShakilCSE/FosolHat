"use server";

// Server actions: functions the login form and the "Log out" button call. They run on the server,
// so they can talk to the API and set the httpOnly login cookies.
import { hasLocale } from "next-intl";
import { cookies } from "next/headers";
import { redirect } from "@/i18n/navigation";
import { routing } from "@/i18n/routing";
import { apiClient } from "@/lib/api";
import { ACCESS_TOKEN_COOKIE, REFRESH_TOKEN_COOKIE, saveTokens } from "./cookies";

export interface RequestCodeResult {
  /** null when it worked; otherwise a key in messages "Errors", e.g. "otp.too_soon". */
  errorCode: string | null;
  /** false when the API doesn't need a code (SMS login switched off in its settings). */
  codeRequired: boolean;
}

/** Step 1 of login: the API sends an SMS code to this number. */
export async function requestCode(phoneNumber: string): Promise<RequestCodeResult> {
  try {
    const { data, error } = await apiClient.POST("/auth/otp/request", {
      body: { phoneNumber: toEnglishDigits(phoneNumber) },
    });

    if (error) {
      return { errorCode: getErrorCode(error), codeRequired: true };
    }

    return { errorCode: null, codeRequired: data.otpRequired };
  } catch {
    return { errorCode: "network", codeRequired: true };
  }
}

/** Step 2 of login: checks the code, saves the tokens in cookies and opens the account page. */
export async function logIn(locale: string, phoneNumber: string, code: string | null): Promise<{ errorCode: string }> {
  let tokens;

  try {
    const { data, error } = await apiClient.POST("/auth/otp/verify", {
      body: { phoneNumber: toEnglishDigits(phoneNumber), code: code === null ? null : toEnglishDigits(code) },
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

// People with a Bangla keyboard type ০১৭১২৩৪৫৬৭৮. The API expects 01712345678.
function toEnglishDigits(text: string): string {
  const banglaDigits = "০১২৩৪৫৬৭৮৯";
  let result = "";

  for (const character of text.trim()) {
    const index = banglaDigits.indexOf(character);
    result += index === -1 ? character : String(index);
  }

  return result;
}
