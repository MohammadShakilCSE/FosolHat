import type { Schema } from "@fosolhat/api-client";

type ComplaintReason = Schema<"ComplaintReason">;
type ComplaintStatus = Schema<"ComplaintStatus">;

export const complaintReasonLabels: Record<ComplaintReason, string> = {
  BadQuality: "Bad quality",
  Damaged: "Damaged",
  ShortWeight: "Short weight",
  Other: "Other",
};

export const complaintStatusColors: Record<ComplaintStatus, string> = {
  Open: "gold",
  Credited: "green",
  Rejected: "red",
};

export const complaintStatuses: ComplaintStatus[] = ["Open", "Credited", "Rejected"];
