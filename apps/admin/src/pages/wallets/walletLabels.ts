import type { Schema } from "@fosolhat/api-client";
import { colors } from "../../theme";

type JournalType = Schema<"JournalType">;

/** How each kind of wallet movement is shown. */
export const journalTypeLabels: Record<JournalType, string> = {
  TopUp: "Top-up",
  DeliveryCharge: "Delivery",
  FarmerPayout: "Farmer payout",
  Adjustment: "Adjustment",
  ComplaintCredit: "Complaint credit",
};

export const journalTypeColors: Record<JournalType, string> = {
  TopUp: "green",
  DeliveryCharge: "blue",
  FarmerPayout: "purple",
  Adjustment: "orange",
  ComplaintCredit: "cyan",
};

/** Red when the buyer owes us, the normal text colour otherwise. */
export function balanceColor(amount: number): string | undefined {
  return amount < 0 ? colors.danger : undefined;
}
