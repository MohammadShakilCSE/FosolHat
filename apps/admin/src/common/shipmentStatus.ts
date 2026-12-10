import type { Schema } from "@fosolhat/api-client";

// The generated type includes null, because a delivery's truck status is null when it isn't on a truck.
type ShipmentStatus = Schema<"ShipmentStatus">;

const labels = {
  Loading: "Loading at hub",
  InTransit: "On the way",
  Arrived: "Arrived in Dhaka",
};

const colors = {
  Loading: "default",
  InTransit: "orange",
  Arrived: "green",
};

/** Shown to people. The statuses must match the backend (Domain/Fulfillment/ShipmentStatus.cs). */
export function shipmentStatusLabel(status: ShipmentStatus): string {
  return status === null ? "Not on a truck" : labels[status];
}

/** The Tag colour for a truck status. */
export function shipmentStatusColor(status: ShipmentStatus): string {
  return status === null ? "default" : colors[status];
}
