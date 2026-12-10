import type { Schema } from "@fosolhat/api-client";
import { Tag } from "antd";

/** "Paid" (green), "Overdue" (red) or "Open" (gold). */
export function InvoiceStatusTag({ invoice }: { invoice: Schema<"InvoiceDto"> }) {
  if (invoice.isOverdue) {
    return <Tag color="red">Overdue</Tag>;
  }
  return <Tag color={invoice.status === "Paid" ? "green" : "gold"}>{invoice.status}</Tag>;
}
