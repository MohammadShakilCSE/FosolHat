/**
 * The API sends calendar days (harvest date, delivery date) as "2026-12-15", without a time.
 * We read them as midnight UTC and must format them with timeZone: "UTC", or the day could shift by one.
 */
export function parseDateOnly(date: string): Date {
  return new Date(`${date}T00:00:00Z`);
}
