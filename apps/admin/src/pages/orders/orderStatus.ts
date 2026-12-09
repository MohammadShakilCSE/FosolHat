import type { Schema } from "@fosolhat/api-client";

type OrderStatus = Schema<"OrderStatus">;

/** Every order status, in the order an order moves through them. Must match the backend (Domain/Ordering/OrderStatus.cs). */
export const orderStatuses: OrderStatus[] = ["Draft", "Locked", "Cancelled"];

export const orderStatusColors: Record<OrderStatus, string> = {
  Draft: "blue",
  Locked: "green",
  Cancelled: "default",
};
