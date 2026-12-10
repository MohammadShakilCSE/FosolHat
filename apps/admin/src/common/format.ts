import dayjs, { type Dayjs } from "dayjs";
import customParseFormat from "dayjs/plugin/customParseFormat";
import timezone from "dayjs/plugin/timezone";
import utc from "dayjs/plugin/utc";
import type { Schema } from "@fosolhat/api-client";

dayjs.extend(customParseFormat);
dayjs.extend(utc);
dayjs.extend(timezone);

// Every date and time in the business is Bangladesh time, whatever the computer's own time zone is.
const bangladesh = "Asia/Dhaka";

/** "Tue 8 Dec 2026, 22:00" in Bangladesh time, from a UTC moment like "2026-12-08T16:00:00+00:00". */
export function formatDateTime(value: string | null | undefined): string {
  if (!value) {
    return "-";
  }
  return dayjs(value).tz(bangladesh).format("ddd D MMM YYYY, HH:mm");
}

/** "Thu 10 Dec 2026", from a calendar date like "2026-12-10". */
export function formatDate(value: string): string {
  return dayjs(value).format("ddd D MMM YYYY");
}

/** A time like "22:00:00" as a Dayjs, for the TimePicker. */
export function parseTime(value: string): Dayjs {
  return dayjs(value, "HH:mm:ss");
}

/** "22:00", from a time like "22:00:00". */
export function formatTime(value: string): string {
  return value.substring(0, 5);
}

/** "2 days 4 hours", "35 minutes" or "passed", until a UTC moment. */
export function formatTimeLeft(value: string, now: number): string {
  const minutesLeft = Math.floor((new Date(value).getTime() - now) / 60_000);
  if (minutesLeft <= 0) {
    return "passed";
  }

  const days = Math.floor(minutesLeft / (24 * 60));
  const hours = Math.floor((minutesLeft % (24 * 60)) / 60);
  const minutes = minutesLeft % 60;

  if (days > 0) {
    return `${days} day${days === 1 ? "" : "s"} ${hours} hour${hours === 1 ? "" : "s"}`;
  }
  if (hours > 0) {
    return `${hours} hour${hours === 1 ? "" : "s"} ${minutes} min`;
  }
  return `${minutes} min`;
}

export const weekDays: Schema<"DayOfWeek">[] = [
  "Saturday",
  "Sunday",
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
];

export const productUnits: Schema<"ProductUnit">[] = ["Kg", "Piece", "Dozen"];
export const markets: Schema<"Market">[] = ["Dhaka", "HubLocal"];

/** "৳60.00": an amount in Bangladeshi taka. */
export function formatTaka(value: number): string {
  // "-৳20.00" reads better than "৳-20.00".
  const sign = value < 0 ? "-" : "";
  return `${sign}৳${Math.abs(value).toFixed(2)}`;
}
