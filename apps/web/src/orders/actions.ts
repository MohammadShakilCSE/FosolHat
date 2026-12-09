"use server";

// Server actions for the order page. They run on the server, so they can read the httpOnly login cookie
// and call the API for the logged-in buyer.
import type { Schema } from "@fosolhat/api-client/fetch";
import { cookies } from "next/headers";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { apiClient, bearer } from "@/lib/api";

type Order = Schema<"OrderDto">;

export interface OrderResult {
  /** The order after the change, or null when it failed. */
  order: Order | null;
  /** null when it worked; otherwise a key in messages "Errors", e.g. "order.cutoff_passed". */
  errorCode: string | null;
}

/** Sets how much of a product the buyer orders this week. 0 takes it out of the order. */
export async function setOrderLine(cycleId: string, productId: string, quantity: number): Promise<OrderResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { order: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.PUT("/orders/cycles/{cycleId}/lines/{productId}", {
      params: { path: { cycleId, productId } },
      body: { quantity },
      headers: bearer(accessToken),
    });

    if (error) {
      return { order: null, errorCode: getErrorCode(response.status, error) };
    }

    return { order: data, errorCode: null };
  } catch {
    return { order: null, errorCode: "network" };
  }
}

/** Cancels the buyer's order. Adding a product again before the cut-off starts a new, empty order. */
export async function cancelOrder(orderId: string): Promise<OrderResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { order: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.POST("/orders/{orderId}/cancel", {
      params: { path: { orderId } },
      headers: bearer(accessToken),
    });

    if (error) {
      return { order: null, errorCode: getErrorCode(response.status, error) };
    }

    return { order: data, errorCode: null };
  } catch {
    return { order: null, errorCode: "network" };
  }
}

// The API answers errors with ProblemDetails: "title" is a stable code such as "order.cutoff_passed".
function getErrorCode(status: number, error: { title?: string | null; errors?: unknown }): string {
  // 401: the login has expired. 403 on a buyer's own order can only mean a team login (Ops, Admin): they can't order.
  if (status === 401) {
    return "session_expired";
  }
  if (status === 403 && error.title !== "order.not_yours") {
    return "not_a_buyer";
  }

  if (error.errors) {
    return "invalid_input";
  }

  return error.title ?? "unknown";
}
