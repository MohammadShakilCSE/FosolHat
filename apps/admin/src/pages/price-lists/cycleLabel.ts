import type { Schema } from "@fosolhat/api-client";
import { formatDate } from "../../common/format";

type Cycle = Schema<"CycleDto">;

/** "Main · opened Sat 5 Dec 2026": how a cycle is named on the price list screens. */
export function cycleLabel(cycle: Cycle): string {
  return `${cycle.scheduleName} · opened ${formatDate(cycle.openDate)}`;
}

/** True while the cycle takes orders, so its price lists may still change (the API checks this too). */
export function isAcceptingOrders(cycle: Cycle, now: number): boolean {
  return cycle.status === "Open" && new Date(cycle.cutoffAt).getTime() > now;
}
