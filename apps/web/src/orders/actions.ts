"use server";

// Server actions for the order page. They run on the server, so they can read the httpOnly login cookie
// and call the API for the logged-in buyer.
import type { Schema } from "@fosolhat/api-client/fetch";
import { cookies } from "next/headers";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { apiClient, bearer } from "@/lib/api";
import { getErrorCode } from "@/lib/apiErrors";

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
/** Changes when on delivery day the order arrives ("Morning" 6–10 am, "Afternoon" 2–8 pm), until the cut-off. */
export async function changeDeliverySlot(orderId: string, deliverySlot: Schema<"DeliverySlot">): Promise<OrderResult> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return { order: null, errorCode: "session_expired" };
  }

  try {
    const { data, error, response } = await apiClient.PUT("/orders/{orderId}/delivery-slot", {
      params: { path: { orderId } },
      body: { deliverySlot },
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
