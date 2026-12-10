"use server";

// Server action for "Add money" on the wallet page. It runs on the server, so it can read the httpOnly login cookie.
import { cookies } from "next/headers";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { apiClient, bearer } from "@/lib/api";
import { getErrorCode } from "@/lib/apiErrors";

export interface StartTopUpResult {
  /** null when it worked; otherwise a key in messages "Errors", e.g. "top_up.provider_unavailable". */
  errorCode: string | null;
  /** The bKash or Nagad payment page to send the buyer to. */
  redirectUrl: string | null;
}

/** Starts an online top-up. The browser then goes to redirectUrl, and bKash/Nagad send the buyer back to /wallet/top-up. */
export async function startTopUp(provider: "Bkash" | "Nagad", amount: number, language: string): Promise<StartTopUpResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { errorCode: "session_expired", redirectUrl: null };
  }

  try {
    const { data, error, response } = await apiClient.POST("/wallet/top-ups", {
      body: { provider, amount, language: language === "bn" ? "bn" : "en" },
      headers: bearer(accessToken),
    });

    if (error || data === undefined) {
      return { errorCode: getErrorCode(response.status, error), redirectUrl: null };
    }

    return { errorCode: null, redirectUrl: data.redirectUrl };
  } catch {
    return { errorCode: "network", redirectUrl: null };
  }
}
