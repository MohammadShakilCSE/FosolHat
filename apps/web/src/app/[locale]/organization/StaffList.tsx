"use client";

import type { Schema } from "@fosolhat/api-client/fetch";
import { useTranslations } from "next-intl";
import { useState, useTransition, type FormEvent } from "react";
import { addStaff, removeStaff, type OrganizationResult } from "@/organizations/actions";

type Organization = Schema<"OrganizationDto">;

interface StaffListProps {
  organization: Organization;
  /** Only the owner adds and removes staff. */
  isOwner: boolean;
  onChanged: (organization: Organization) => void;
}

/** Everyone who orders for the organization. The owner adds staff by phone number and removes them. */
export function StaffList({ organization, isOwner, onChanged }: StaffListProps) {
  const t = useTranslations();
  const [phoneNumber, setPhoneNumber] = useState("");
  const [errorCode, setErrorCode] = useState<string | null>(null);
  const [isSaving, startTransition] = useTransition();

  function save(change: () => Promise<OrganizationResult>, afterSuccess?: () => void) {
    startTransition(async () => {
      const result = await change();
      setErrorCode(result.errorCode);
      if (result.organization !== null) {
        onChanged(result.organization);
        afterSuccess?.();
      }
    });
  }

  function add(event: FormEvent) {
    event.preventDefault();
    save(() => addStaff(phoneNumber), () => setPhoneNumber(""));
  }

  function remove(userId: string, memberPhone: string) {
    if (window.confirm(t("Organization.removeConfirm", { phone: memberPhone }))) {
      save(() => removeStaff(userId));
    }
  }

  const errorMessage = errorCode === null ? null : t.has(`Errors.${errorCode}`) ? t(`Errors.${errorCode}`) : t("Errors.unknown");

  return (
    <section className="rounded-lg border border-border bg-surface p-6 shadow-sm">
      <h2 className="text-lg font-bold">{t("Organization.members")}</h2>
      <p className="mt-1 text-sm text-text-secondary">{t("Organization.membersIntro")}</p>

      <ul className="mt-4 divide-y divide-border-light">
        {organization.members.map((member) => (
          <li key={member.userId} className="flex items-center justify-between gap-4 py-2.5">
            <div>
              <p className="font-medium">{member.phoneNumber}</p>
              <p className="text-sm text-text-secondary">{t(`Organization.roles.${member.role}`)}</p>
            </div>
            {isOwner && member.role === "Staff" && (
              <button
                type="button"
                disabled={isSaving}
                onClick={() => remove(member.userId, member.phoneNumber)}
                className="rounded-md border border-border px-3 py-1.5 text-sm font-semibold transition-colors duration-200 hover:border-danger hover:text-danger disabled:opacity-60"
              >
                {t("Organization.remove")}
              </button>
            )}
          </li>
        ))}
      </ul>

      {isOwner && (
        <form onSubmit={add} className="mt-4 flex flex-wrap gap-2">
          <input
            required
            inputMode="tel"
            placeholder="01712345678"
            aria-label={t("Organization.staffPhone")}
            value={phoneNumber}
            onChange={(e) => setPhoneNumber(e.target.value)}
            className="min-w-0 flex-1 rounded-md border border-border bg-surface px-4 py-2.5 outline-none focus:border-primary focus:ring-2 focus:ring-primary-light"
          />
          <button
            type="submit"
            disabled={isSaving}
            className="rounded-md bg-primary px-5 py-2.5 font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover disabled:opacity-60"
          >
            {t("Organization.addStaff")}
          </button>
        </form>
      )}

      {errorMessage && (
        <p role="alert" className="mt-3 rounded-md bg-danger/10 p-3 text-sm text-danger">
          {errorMessage}
        </p>
      )}
    </section>
  );
}
