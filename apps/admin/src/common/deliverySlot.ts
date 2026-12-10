import type { Schema } from "@fosolhat/api-client";

type DeliverySlot = Schema<"DeliverySlot">;

/** When on delivery day, as shown to the team. Must match the backend (Domain/Common/DeliverySlot.cs). */
export const deliverySlotLabels: Record<DeliverySlot, string> = {
  Morning: "Morning 6–10 am",
  Afternoon: "Afternoon 2–8 pm",
};

export const deliverySlotColors: Record<DeliverySlot, string> = {
  Morning: "gold",
  Afternoon: "purple",
};
