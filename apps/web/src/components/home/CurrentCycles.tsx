import type { Schema } from "@fosolhat/api-client/fetch";
import { getFormatter, getTranslations } from "next-intl/server";
import { connection } from "next/server";
import { Notice } from "@/components/Notice";
import { apiClient } from "@/lib/api";
import { parseDateOnly } from "@/lib/dates";
import { Countdown } from "./Countdown";

type Cycle = Schema<"CycleDto">;

/** The weeks taking orders right now, each with its cut-off countdown. Loaded fresh on every visit. */
export async function CurrentCycles() {
  // Wait for a real visitor: the cycles change during the week, so they must not be baked in at build time.
  await connection();
  const t = await getTranslations("Home");

  let cycles: Cycle[] | undefined;
  try {
    const { data } = await apiClient.GET("/cycles/current");
    cycles = data;
  } catch {
    cycles = undefined;
  }

  if (cycles === undefined) {
    return <Notice text={t("cyclesError")} />;
  }

  if (cycles.length === 0) {
    return <Notice text={t("noCycles")} />;
  }

  return (
    <div className="grid gap-4 sm:grid-cols-2">
      {cycles.map((cycle) => (
        <CycleCard key={cycle.id} cycle={cycle} />
      ))}
    </div>
  );
}

async function CycleCard({ cycle }: { cycle: Cycle }) {
  const t = await getTranslations("Cycle");
  const format = await getFormatter();

  // cutoffAt is a moment in time (shown in Bangladesh time); harvest and delivery are calendar days.
  const cutoff = format.dateTime(new Date(cycle.cutoffAt), {
    weekday: "long",
    day: "numeric",
    month: "long",
    hour: "numeric",
    minute: "2-digit",
  });
  const dayFormat = { weekday: "long", day: "numeric", month: "long", timeZone: "UTC" } as const;
  const harvest = format.dateTime(parseDateOnly(cycle.harvestDate), dayFormat);
  const delivery = format.dateTime(parseDateOnly(cycle.deliveryDate), dayFormat);

  return (
    <article className="rounded-lg border border-border bg-surface p-5 shadow-sm transition-shadow duration-200 hover:shadow-md">
      <p className="text-sm font-medium text-text-secondary">{cycle.scheduleName}</p>
      <Countdown cutoffAt={cycle.cutoffAt} />

      <dl className="mt-4 grid gap-2 text-sm sm:text-base">
        <DateRow label={t("orderBy")} value={cutoff} />
        <DateRow label={t("harvest")} value={harvest} />
        <DateRow label={t("delivery")} value={delivery} />
      </dl>
    </article>
  );
}

function DateRow({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex justify-between gap-4 border-t border-border-light pt-2">
      <dt className="text-text-secondary">{label}</dt>
      <dd className="text-right font-medium">{value}</dd>
    </div>
  );
}
