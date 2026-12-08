"use client";

import { useTranslations } from "next-intl";
import { useSyncExternalStore } from "react";

/** "Orders close in 2 days 4 hours", updated every few seconds in the browser. */
export function Countdown({ cutoffAt }: { cutoffAt: string }) {
  const t = useTranslations("Cycle");
  const currentMinute = useSyncExternalStore(subscribeToClock, getCurrentMinute, getServerMinute);

  // On the server we don't show a time: it would be out of date by the time the page arrives.
  if (currentMinute === null) {
    return <p className="mt-2 h-8" />;
  }

  const minutesLeft = Math.floor((new Date(cutoffAt).getTime() - currentMinute * 60_000) / 60_000);
  if (minutesLeft < 0) {
    return <p className="mt-2 inline-block rounded-full bg-surface-secondary px-3 py-1 font-semibold text-text-secondary">{t("closed")}</p>;
  }

  const days = Math.floor(minutesLeft / (24 * 60));
  const hours = Math.floor((minutesLeft % (24 * 60)) / 60);
  const minutes = minutesLeft % 60;

  // Show the two biggest units: "2 days 4 hours", "3 hours 20 minutes", "12 minutes". Leave out a zero: "2 days".
  const parts: string[] = [];
  if (days > 0) {
    parts.push(t("days", { count: days }));
    if (hours > 0) {
      parts.push(t("hours", { count: hours }));
    }
  } else if (hours > 0) {
    parts.push(t("hours", { count: hours }));
    if (minutes > 0) {
      parts.push(t("minutes", { count: minutes }));
    }
  } else if (minutes > 0) {
    parts.push(t("minutes", { count: minutes }));
  } else {
    parts.push(t("lessThanAMinute"));
  }

  return <p className="mt-2 inline-block rounded-full bg-accent-light px-3 py-1 font-semibold text-primary-dark ring-1 ring-accent">{t("closesIn", { time: parts.join(" ") })}</p>;
}

// A tiny "clock" for useSyncExternalStore: React re-renders when the minute changes.
function subscribeToClock(onChange: () => void) {
  const timer = setInterval(onChange, 5_000);
  return () => clearInterval(timer);
}

function getCurrentMinute(): number {
  return Math.floor(Date.now() / 60_000);
}

function getServerMinute(): null {
  return null;
}
