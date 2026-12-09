"use server";

// Server actions for the standing order (the order repeated every week). They run on the server,
// so they can read the httpOnly login cookie and call the API for the logged-in buyer.
import type { Schema } from "@fosolhat/api-client/fetch";
import { cookies } from "next/headers";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { apiClient, bearer } from "@/lib/api";
import { getErrorCode } from "@/lib/apiErrors";

type StandingOrder = Schema<"StandingOrderDto">;

export interface StandingOrderResult {
  /** The standing order after the change, or null when it failed (or after deleting it). */
  standingOrder: StandingOrder | null;
  /** null when it worked; otherwise a key in messages "Errors", e.g. "standing_order.no_lines". */
  errorCode: string | null;
}

/** Repeats this order every week: its products and quantities become the standing order. */
export async function saveStandingOrderFromOrder(orderId: string): Promise<StandingOrderResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { standingOrder: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.POST("/standing-order/from-order/{orderId}", {
      params: { path: { orderId } },
      headers: bearer(accessToken),
    });

    if (error) {
      return { standingOrder: null, errorCode: getErrorCode(response.status, error) };
    }

    return { standingOrder: data, errorCode: null };
  } catch {
    return { standingOrder: null, errorCode: "network" };
  }
}

/** Pauses the standing order: no new weekly orders until it is resumed. */
export async function pauseStandingOrder(): Promise<StandingOrderResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { standingOrder: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.POST("/standing-order/pause", { headers: bearer(accessToken) });

    if (error) {
      return { standingOrder: null, errorCode: getErrorCode(response.status, error) };
    }

    return { standingOrder: data, errorCode: null };
  } catch {
    return { standingOrder: null, errorCode: "network" };
  }
}

/** Resumes the standing order: the next open week without an order is filled in from it. */
export async function resumeStandingOrder(): Promise<StandingOrderResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { standingOrder: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.POST("/standing-order/resume", { headers: bearer(accessToken) });

    if (error) {
      return { standingOrder: null, errorCode: getErrorCode(response.status, error) };
    }

    return { standingOrder: data, errorCode: null };
  } catch {
    return { standingOrder: null, errorCode: "network" };
  }
}

/** Deletes the standing order. Orders already created from it stay as they are. */
export async function deleteStandingOrder(): Promise<StandingOrderResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { standingOrder: null, errorCode: "session_expired" };
  }

  try {
    const { error, response } = await apiClient.DELETE("/standing-order", { headers: bearer(accessToken) });

    if (error) {
      return { standingOrder: null, errorCode: getErrorCode(response.status, error) };
    }

    return { standingOrder: null, errorCode: null };
  } catch {
    return { standingOrder: null, errorCode: "network" };
  }
}
