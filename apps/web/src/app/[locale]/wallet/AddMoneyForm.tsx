"use client";

import { useFormatter, useLocale, useTranslations } from "next-intl";
import { useState, useTransition } from "react";
import { startTopUp } from "@/wallet/actions";

type Provider = "Bkash" | "Nagad";

// The providers' own colours, so buyers recognise the buttons at a glance.
const providerButtonClass: Record<Provider, string> = {
  Bkash: "bg-[#E2136E] hover:bg-[#c10f5d]",
  Nagad: "bg-[#EC1C24] hover:bg-[#c9151c]",
};

const quickAmounts = [500, 1000, 2000, 5000];

interface AddMoneyFormProps {
  /** The providers switched on in the API, e.g. ["Bkash", "Nagad"]. */
  providers: Provider[];
  minAmount: number;
  maxAmount: number;
  /** What the buyer owes (0 if nothing): offered as the first amount. */
  amountOwed: number;
}

/** "Add money": an amount and one button per provider. The button sends the buyer to bKash's or Nagad's page. */
export function AddMoneyForm({ providers, minAmount, maxAmount, amountOwed }: AddMoneyFormProps) {
  const t = useTranslations();
  const locale = useLocale();
  const format = useFormatter();
  const [amount, setAmount] = useState(amountOwed > 0 ? String(Math.ceil(amountOwed)) : "1000");
  const [errorCode, setErrorCode] = useState<string | null>(null);
  const [isStarting, startTransition] = useTransition();

  const value = Number(amount);
  const isValid = Number.isFinite(value) && value >= minAmount && value <= maxAmount;

  function pay(provider: Provider) {
    startTransition(async () => {
      const result = await startTopUp(provider, value, locale);
      setErrorCode(result.errorCode);
      if (result.redirectUrl !== null) {
        // bKash and Nagad are other websites: a full page change, not a client-side navigation.
        window.location.href = result.redirectUrl;
      }
    });
  }

  const errorMessage = errorCode === null ? null : t.has(`Errors.${errorCode}`) ? t(`Errors.${errorCode}`) : t("Errors.unknown");

  return (
    <section className="rounded-lg border border-border bg-surface p-6 shadow-sm">
      <h2 className="text-lg font-bold">{t("Wallet.addMoney.title")}</h2>
      <p className="mt-1 text-text-secondary">{t("Wallet.addMoney.hint")}</p>

      <label className="mt-4 block text-sm font-medium" htmlFor="top-up-amount">
        {t("Wallet.addMoney.amount")}
      </label>
      <div className="mt-1 flex items-center gap-2">
        <span className="text-xl font-bold">৳</span>
        <input
          id="top-up-amount"
          type="number"
          inputMode="decimal"
          min={minAmount}
          max={maxAmount}
          step="1"
          value={amount}
          onChange={(event) => setAmount(event.target.value)}
          className="w-40 rounded-md border border-border bg-surface px-3 py-2 text-lg"
        />
      </div>
      <div className="mt-2 flex flex-wrap gap-2">
        {quickAmounts.map((quick) => (
          <button
            key={quick}
            type="button"
            onClick={() => setAmount(String(quick))}
            className="rounded-full border border-border px-3 py-1 text-sm transition-colors duration-200 hover:bg-surface-secondary"
          >
            ৳{format.number(quick)}
          </button>
        ))}
      </div>
      {!isValid && (
        <p className="mt-2 text-sm text-danger">{t("Wallet.addMoney.limits", { min: minAmount, max: maxAmount })}</p>
      )}

      <div className="mt-4 flex flex-col gap-2 sm:flex-row">
        {providers.map((provider) => (
          <button
            key={provider}
            type="button"
            disabled={!isValid || isStarting}
            onClick={() => pay(provider)}
            className={`rounded-md px-6 py-3 font-semibold text-text-on-primary transition-colors duration-200 disabled:opacity-50 ${providerButtonClass[provider]}`}
          >
            {t(`Wallet.addMoney.payWith.${provider}`)}
          </button>
        ))}
      </div>
      {isStarting && <p className="mt-2 text-sm text-text-secondary">{t("Wallet.addMoney.opening")}</p>}
      {errorMessage && (
        <p role="alert" className="mt-2 text-sm text-danger">
          {errorMessage}
        </p>
      )}
    </section>
  );
}
