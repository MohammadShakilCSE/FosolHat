"use client";

import type { Schema } from "@fosolhat/api-client/fetch";
import { useFormatter, useLocale, useTranslations } from "next-intl";
import { useState, useTransition } from "react";
import { Link } from "@/i18n/navigation";
import {
  deleteStandingOrder,
  pauseStandingOrder,
  resumeStandingOrder,
  type StandingOrderResult,
} from "@/standing-orders/actions";

type StandingOrder = Schema<"StandingOrderDto">;

interface StandingOrderManagerProps {
  initialStandingOrder: StandingOrder;
}

/** The standing order's products, whether it is active or paused, and the buttons to pause, resume or delete it. */
export function StandingOrderManager({ initialStandingOrder }: StandingOrderManagerProps) {
  const t = useTranslations();
  const format = useFormatter();
  const locale = useLocale();

  // null after deleting it.
  const [standingOrder, setStandingOrder] = useState<StandingOrder | null>(initialStandingOrder);
  const [errorCode, setErrorCode] = useState<string | null>(null);
  const [isSaving, startTransition] = useTransition();

  function save(change: () => Promise<StandingOrderResult>, isDelete: boolean) {
    startTransition(async () => {
      const result = await change();
      setErrorCode(result.errorCode);
      if (result.errorCode !== null) {
        return;
      }
      if (isDelete) {
        setStandingOrder(null);
      } else {
        setStandingOrder(result.standingOrder);
      }
    });
  }

  function remove() {
    if (window.confirm(t("StandingOrder.deleteConfirm"))) {
      save(deleteStandingOrder, true);
    }
  }

  const errorMessage = errorCode === null ? null : t.has(`Errors.${errorCode}`) ? t(`Errors.${errorCode}`) : t("Errors.unknown");

  if (standingOrder === null) {
    return (
      <div className="mt-8 space-y-4 rounded-lg border border-border bg-surface p-6 shadow-sm">
        <p className="text-lg">{t("StandingOrder.deleted")}</p>
        <Link href="/order" className="inline-block font-semibold text-primary underline">
          {t("StandingOrder.goToOrder")}
        </Link>
      </div>
    );
  }

  return (
    <div className="mt-8 space-y-6 rounded-lg border border-border bg-surface p-6 shadow-sm">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="text-xl font-bold">{t("StandingOrder.everyWeek")}</h2>
        <span
          className={
            standingOrder.isPaused
              ? "rounded-full bg-surface-secondary px-3 py-1 text-sm font-semibold text-text-secondary"
              : "rounded-full bg-primary-light px-3 py-1 text-sm font-semibold text-primary-dark"
          }
        >
          {standingOrder.isPaused ? t("StandingOrder.paused") : t("StandingOrder.active")}
        </span>
      </div>

      <ul className="divide-y divide-border-light">
        {standingOrder.lines.map((line) => (
          <li key={line.productId} className="flex justify-between gap-3 py-2">
            <span>{locale === "bn" ? line.productNameBn : line.productNameEn}</span>
            <span className="font-medium">
              {format.number(line.quantity)} {t(`UnitShort.${line.unit}`)}
            </span>
          </li>
        ))}
      </ul>

      <p className="text-sm text-text-secondary">
        {standingOrder.isPaused ? t("StandingOrder.pausedHelp") : t("StandingOrder.activeHelp")}
      </p>
      <p className="text-sm text-text-secondary">{t("StandingOrder.changeHelp")}</p>

      {errorMessage && (
        <p role="alert" className="rounded-md bg-danger/10 p-3 text-sm text-danger">
          {errorMessage}
        </p>
      )}

      <div className="flex flex-wrap gap-3">
        {standingOrder.isPaused ? (
          <button
            type="button"
            onClick={() => save(resumeStandingOrder, false)}
            disabled={isSaving}
            className="rounded-md bg-primary px-5 py-2.5 font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover disabled:opacity-60"
          >
            {t("StandingOrder.resume")}
          </button>
        ) : (
          <button
            type="button"
            onClick={() => save(pauseStandingOrder, false)}
            disabled={isSaving}
            className="rounded-md border border-border bg-surface px-5 py-2.5 font-semibold text-text-primary transition-colors duration-200 hover:bg-surface-secondary disabled:opacity-60"
          >
            {t("StandingOrder.pause")}
          </button>
        )}
        <button
          type="button"
          onClick={remove}
          disabled={isSaving}
          className="rounded-md border border-border bg-surface px-5 py-2.5 font-semibold text-text-primary transition-colors duration-200 hover:border-danger hover:text-danger disabled:opacity-60"
        >
          {t("StandingOrder.delete")}
        </button>
      </div>
    </div>
  );
}
