"use client";

import type { Schema } from "@fosolhat/api-client/fetch";
import { useTranslations } from "next-intl";
import { useState, type FormEvent } from "react";

type ProductUnit = Schema<"ProductUnit">;

interface QuantityControlProps {
  /** The quantity saved in the order (0 = not ordered). */
  quantity: number;
  unit: ProductUnit;
  disabled: boolean;
  /** Called with the new quantity; 0 takes the product out of the order. */
  onChange: (quantity: number) => void;
}

/**
 * "Add" for a product that isn't ordered yet; otherwise − [quantity] + .
 * Kilograms go up and down by half a kilo, pieces and dozens by one. A typed quantity is saved on Enter or when leaving the box.
 */
export function QuantityControl({ quantity, unit, disabled, onChange }: QuantityControlProps) {
  const t = useTranslations();
  const step = unit === "Kg" ? 0.5 : 1;

  // What is in the box while typing. null = not typing: show the saved quantity.
  const [typed, setTyped] = useState<string | null>(null);

  function saveTyped(event?: FormEvent) {
    event?.preventDefault();
    if (typed === null) {
      return;
    }

    const value = Number(typed);
    setTyped(null);
    // Not a number, or nothing changed: just show the saved quantity again.
    if (Number.isNaN(value) || value < 0 || value === quantity) {
      return;
    }
    onChange(value);
  }

  if (quantity === 0 && typed === null) {
    return (
      <button
        type="button"
        disabled={disabled}
        onClick={() => onChange(1)}
        className="rounded-full bg-primary px-5 py-2 text-sm font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover disabled:opacity-60"
      >
        {t("Order.add")}
      </button>
    );
  }

  const buttonClass =
    "flex size-9 items-center justify-center rounded-full border border-border text-lg font-bold text-primary-dark transition-colors duration-200 hover:bg-surface-secondary disabled:opacity-60";

  return (
    // noValidate: "step" only sets how far − and + move. Any amount the API accepts (2.3 kg) must be allowed when typed.
    <form onSubmit={saveTyped} noValidate className="flex items-center gap-2">
      <button
        type="button"
        disabled={disabled}
        aria-label={t("Order.less")}
        onClick={() => onChange(Math.max(0, quantity - step))}
        className={buttonClass}
      >
        −
      </button>
      <input
        type="number"
        inputMode="decimal"
        min={0}
        step={step}
        disabled={disabled}
        aria-label={t("Order.quantity")}
        value={typed ?? String(quantity)}
        onChange={(event) => setTyped(event.target.value)}
        onBlur={() => saveTyped()}
        className="w-20 rounded-md border border-border bg-surface px-2 py-1.5 text-center outline-none focus:border-primary focus:ring-2 focus:ring-primary-light"
      />
      <span className="w-10 text-sm text-text-secondary">{t(`UnitShort.${unit}`)}</span>
      <button
        type="button"
        disabled={disabled}
        aria-label={t("Order.more")}
        onClick={() => onChange(quantity + step)}
        className={buttonClass}
      >
        +
      </button>
    </form>
  );
}
