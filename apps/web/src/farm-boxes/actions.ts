"use server";

// Server actions for the farm box subscription (a ready-made box ordered for the buyer every week).
// They run on the server, so they can read the httpOnly login cookie and call the API for the logged-in buyer.
import type { Schema } from "@fosolhat/api-client/fetch";
import { cookies } from "next/headers";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { apiClient, bearer } from "@/lib/api";
import { getErrorCode } from "@/lib/apiErrors";

type FarmBoxSubscription = Schema<"FarmBoxSubscriptionDto">;

export interface FarmBoxSubscriptionResult {
  /** The subscription after the change, or null when it failed (or after cancelling it). */
  subscription: FarmBoxSubscription | null;
  /** null when it worked; otherwise a key in messages "Errors", e.g. "farm_box_subscription.has_standing_order". */
  errorCode: string | null;
}

/** Subscribes to a box, or switches to another box when already subscribed. */
export async function subscribeToFarmBox(farmBoxId: string): Promise<FarmBoxSubscriptionResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { subscription: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.PUT("/farm-box-subscription", {
      body: { farmBoxId },
      headers: bearer(accessToken),
    });

    if (error) {
      return { subscription: null, errorCode: getErrorCode(response.status, error) };
    }

    return { subscription: data, errorCode: null };
  } catch {
    return { subscription: null, errorCode: "network" };
  }
}

/** Pauses the subscription: no boxes are ordered until it is resumed. */
export async function pauseFarmBox(): Promise<FarmBoxSubscriptionResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { subscription: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.POST("/farm-box-subscription/pause", {
      headers: bearer(accessToken),
    });

    if (error) {
      return { subscription: null, errorCode: getErrorCode(response.status, error) };
    }

    return { subscription: data, errorCode: null };
  } catch {
    return { subscription: null, errorCode: "network" };
  }
}

/** Resumes the subscription: the next week's box is ordered again. */
export async function resumeFarmBox(): Promise<FarmBoxSubscriptionResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { subscription: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.POST("/farm-box-subscription/resume", {
      headers: bearer(accessToken),
    });

    if (error) {
      return { subscription: null, errorCode: getErrorCode(response.status, error) };
    }

    return { subscription: data, errorCode: null };
  } catch {
    return { subscription: null, errorCode: "network" };
  }
}

/** Cancels the subscription. Orders already created from it stay as they are. */
export async function cancelFarmBox(): Promise<FarmBoxSubscriptionResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { subscription: null, errorCode: "session_expired" };
  }

  try {
    const { error, response } = await apiClient.DELETE("/farm-box-subscription", { headers: bearer(accessToken) });

    if (error) {
      return { subscription: null, errorCode: getErrorCode(response.status, error) };
    }

    return { subscription: null, errorCode: null };
  } catch {
    return { subscription: null, errorCode: "network" };
  }
}
