"use client";

import type { Schema } from "@fosolhat/api-client/fetch";
import { useTranslations } from "next-intl";
import { useState, useTransition, type FormEvent } from "react";
import { createOrganization, updateOrganization } from "@/organizations/actions";

type Organization = Schema<"OrganizationDto">;
type SaveOrganizationRequest = Schema<"SaveOrganizationRequest">;
type OrganizationType = Schema<"OrganizationType">;

const TYPES: OrganizationType[] = ["Restaurant", "Shop", "Household"];

interface OrganizationFormProps {
  /** create = first set-up; edit = the owner changes the details. */
  mode: "create" | "edit";
  initialValues: SaveOrganizationRequest;
  onSaved: (organization: Organization) => void;
  onCancel?: () => void;
}

/** Name, type, contact phone, delivery address and area. The API checks everything again. */
export function OrganizationForm({ mode, initialValues, onSaved, onCancel }: OrganizationFormProps) {
  const t = useTranslations();
  const [values, setValues] = useState<SaveOrganizationRequest>({
    name: initialValues.name,
    type: initialValues.type,
    contactPhone: initialValues.contactPhone,
    deliveryAddress: initialValues.deliveryAddress,
    area: initialValues.area,
  });
  const [errorCode, setErrorCode] = useState<string | null>(null);
  const [isSaving, startTransition] = useTransition();

  function change(field: keyof SaveOrganizationRequest, value: string) {
    setValues({ ...values, [field]: value });
  }

  function save(event: FormEvent) {
    event.preventDefault();
    startTransition(async () => {
      const result = mode === "create" ? await createOrganization(values) : await updateOrganization(values);
      setErrorCode(result.errorCode);
      if (result.organization !== null) {
        onSaved(result.organization);
      }
    });
  }

  // The API's error codes ("organization.already_member") are keys in messages/*.json under "Errors".
  const errorMessage = errorCode === null ? null : t.has(`Errors.${errorCode}`) ? t(`Errors.${errorCode}`) : t("Errors.unknown");

  const inputClass =
    "mt-1 w-full rounded-md border border-border bg-surface px-4 py-2.5 text-text-primary outline-none transition-colors duration-200 placeholder:text-text-muted focus:border-primary focus:ring-2 focus:ring-primary-light";

  return (
    <form onSubmit={save} className="space-y-5 rounded-lg border border-border bg-surface p-6 shadow-sm">
      <fieldset>
        <legend className="font-medium">{t("Organization.type")}</legend>
        <div className="mt-2 grid grid-cols-3 gap-2">
          {TYPES.map((type) => (
            <label
              key={type}
              className={`cursor-pointer rounded-md border px-3 py-2.5 text-center text-sm font-semibold transition-colors duration-200 ${
                values.type === type ? "border-primary bg-primary-light text-primary-dark" : "border-border hover:bg-surface-secondary"
              }`}
            >
              <input
                type="radio"
                name="type"
                value={type}
                checked={values.type === type}
                onChange={() => change("type", type)}
                className="sr-only"
              />
              {t(`Organization.types.${type}`)}
            </label>
          ))}
        </div>
      </fieldset>

      <label className="block">
        <span className="font-medium">{t("Organization.name")}</span>
        <input required minLength={2} maxLength={150} value={values.name} onChange={(e) => change("name", e.target.value)} className={inputClass} />
      </label>

      <label className="block">
        <span className="font-medium">{t("Organization.contactPhone")}</span>
        <input
          required
          inputMode="tel"
          placeholder="01712345678"
          value={values.contactPhone}
          onChange={(e) => change("contactPhone", e.target.value)}
          className={inputClass}
        />
      </label>

      <label className="block">
        <span className="font-medium">{t("Organization.deliveryAddress")}</span>
        <textarea
          required
          minLength={5}
          maxLength={500}
          rows={3}
          value={values.deliveryAddress}
          onChange={(e) => change("deliveryAddress", e.target.value)}
          className={inputClass}
        />
      </label>

      <label className="block">
        <span className="font-medium">{t("Organization.area")}</span>
        <input
          required
          minLength={2}
          maxLength={100}
          placeholder={t("Organization.areaPlaceholder")}
          value={values.area}
          onChange={(e) => change("area", e.target.value)}
          className={inputClass}
        />
      </label>

      {errorMessage && (
        <p role="alert" className="rounded-md bg-danger/10 p-3 text-sm text-danger">
          {errorMessage}
        </p>
      )}

      <div className="flex gap-3">
        <button
          type="submit"
          disabled={isSaving}
          className="flex-1 rounded-md bg-primary px-4 py-3 font-bold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover disabled:opacity-60"
        >
          {mode === "create" ? t("Organization.create") : t("Organization.save")}
        </button>
        {onCancel && (
          <button
            type="button"
            onClick={onCancel}
            className="rounded-md border border-border px-5 py-3 font-semibold transition-colors duration-200 hover:bg-surface-secondary"
          >
            {t("Organization.cancel")}
          </button>
        )}
      </div>
    </form>
  );
}
