import type { Schema } from "@fosolhat/api-client";

type DeliveryStatus = Schema<"DeliveryStatus">;

/** Every delivery status, in the order a delivery moves through them. Must match the backend (Domain/Fulfillment/DeliveryStatus.cs). */
export const deliveryStatuses: DeliveryStatus[] = ["Pending", "Packed", "OutForDelivery", "Delivered"];

/** Shown to people: "Packing" reads better than "Pending" at the hub. */
export const deliveryStatusLabels: Record<DeliveryStatus, string> = {
  Pending: "Packing",
  Packed: "Packed",
  OutForDelivery: "Out for delivery",
  Delivered: "Delivered",
};

export const deliveryStatusColors: Record<DeliveryStatus, string> = {
  Pending: "default",
  Packed: "blue",
  OutForDelivery: "orange",
  Delivered: "green",
};
