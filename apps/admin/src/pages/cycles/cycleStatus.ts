import type { Schema } from "@fosolhat/api-client";

type CycleStatus = Schema<"CycleStatus">;

/** The order a cycle moves through. Must match the backend (Domain/Cycles/Cycle.cs, Advance). */
export const cycleStatuses: CycleStatus[] = ["Open", "Locked", "Allocated", "Harvesting", "InTransit", "Delivered", "Settled"];

export const cycleStatusColors: Record<CycleStatus, string> = {
  Open: "green",
  Locked: "orange",
  Allocated: "gold",
  Harvesting: "lime",
  InTransit: "blue",
  Delivered: "cyan",
  Settled: "default",
};

/** The status "Next step" moves to, or null when the cycle is settled. */
export function nextStatus(status: CycleStatus): CycleStatus | null {
  const index = cycleStatuses.indexOf(status);
  return index < cycleStatuses.length - 1 ? cycleStatuses[index + 1] : null;
}