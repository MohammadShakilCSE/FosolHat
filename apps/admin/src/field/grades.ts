import type { Schema } from "@fosolhat/api-client";

type HarvestGrade = Schema<"HarvestGrade">;

/** Tag colours for the harvest grades: A is paid extra, B the normal price, Reject nothing. */
export const gradeColors: Record<HarvestGrade, string> = {
  A: "green",
  B: "blue",
  Reject: "red",
};
