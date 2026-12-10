"use client";

import { useTranslations } from "next-intl";
import { useState, useTransition } from "react";
import { useRouter } from "@/i18n/navigation";
import { createComplaint } from "@/complaints/actions";

const reasons = ["BadQuality", "Damaged", "ShortWeight", "Other"] as const;

interface ReportProblemFormProps {
  deliveryId: string;
  productId: string;
  productName: string;
  /** "Kg", "Piece" or "Dozen". */
  unit: string;
  acceptedQuantity: number;
}

/** "Report a problem" for one delivered product: opens a small form with reason, quantity, description and photo. */
export function ReportProblemForm({ deliveryId, productId, productName, unit, acceptedQuantity }: ReportProblemFormProps) {
  const t = useTranslations();
  const router = useRouter();
  const [isOpen, setIsOpen] = useState(false);
  const [errorCode, setErrorCode] = useState<string | null>(null);
  const [isSending, startTransition] = useTransition();

  function submit(form: FormData) {
    startTransition(async () => {
      const result = await createComplaint(form);
      setErrorCode(result.errorCode);
      if (result.errorCode === null) {
        setIsOpen(false);
        // Reload the page's data: the product now shows "Reported" and the complaint appears in the list.
        router.refresh();
      }
    });
  }

  if (!isOpen) {
    return (
      <button
        type="button"
        onClick={() => setIsOpen(true)}
        className="rounded-md border border-border bg-surface px-3 py-1.5 text-sm font-semibold text-primary transition-colors duration-200 hover:bg-surface-secondary"
      >
        {t("Complaints.report")}
      </button>
    );
  }

  const errorMessage = errorCode === null ? null : t.has(`Errors.${errorCode}`) ? t(`Errors.${errorCode}`) : t("Errors.unknown");
  const inputClass = "mt-1 w-full rounded-md border border-border bg-surface px-3 py-2";

  return (
    <form action={submit} className="mt-3 w-full space-y-3 rounded-lg border border-border bg-surface-secondary p-4">
      <p className="font-semibold">{t("Complaints.formTitle", { product: productName })}</p>
      <input type="hidden" name="deliveryId" value={deliveryId} />
      <input type="hidden" name="productId" value={productId} />

      <label className="block text-sm">
        {t("Complaints.reason")}
        <select name="reason" defaultValue="BadQuality" className={inputClass}>
          {reasons.map((reason) => (
            <option key={reason} value={reason}>
              {t(`Complaints.reasons.${reason}`)}
            </option>
          ))}
        </select>
      </label>

      <label className="block text-sm">
        {t("Complaints.quantity", { unit: t(`UnitShort.${unit}`), max: acceptedQuantity })}
        <input
          name="quantity"
          type="number"
          required
          min={unit === "Kg" ? 0.001 : 1}
          step={unit === "Kg" ? 0.001 : 1}
          max={acceptedQuantity}
          defaultValue={acceptedQuantity}
          className={inputClass}
        />
      </label>

      <label className="block text-sm">
        {t("Complaints.description")}
        <textarea name="description" rows={3} maxLength={500} className={inputClass} />
      </label>

      <label className="block text-sm">
        {t("Complaints.photo")}
        <input name="photo" type="file" accept="image/jpeg,image/png,image/webp" className="mt-1 block w-full text-sm" />
      </label>

      {errorMessage && (
        <p role="alert" className="text-sm text-danger">
          {errorMessage}
        </p>
      )}

      <div className="flex gap-3">
        <button
          type="submit"
          disabled={isSending}
          className="rounded-md bg-primary px-4 py-2 font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover disabled:opacity-60"
        >
          {isSending ? t("Complaints.sending") : t("Complaints.send")}
        </button>
        <button
          type="button"
          onClick={() => setIsOpen(false)}
          className="rounded-md border border-border bg-surface px-4 py-2 font-semibold"
        >
          {t("Complaints.cancel")}
        </button>
      </div>
    </form>
  );
}
