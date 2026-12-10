import type { Schema } from "@fosolhat/api-client";

type OrderStatus = Schema<"OrderStatus">;

/** Every order status, in the order an order moves through them. Must match the backend (Domain/Ordering/OrderStatus.cs). */
export const orderStatuses: OrderStatus[] = ["Draft", "OnHold", "Locked", "Cancelled"];

export const orderStatusColors: Record<OrderStatus, string> = {
  Draft: "blue",
  OnHold: "orange",
  Locked: "green",
  Cancelled: "default",
};

/** How a status is shown: "OnHold" reads better as "On hold". */
export const orderStatusLabels: Record<OrderStatus, string> = {
  Draft: "Draft",
  OnHold: "On hold",
  Locked: "Locked",
  Cancelled: "Cancelled",
};
