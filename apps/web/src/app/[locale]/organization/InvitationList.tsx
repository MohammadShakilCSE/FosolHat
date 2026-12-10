"use client";

import type { Schema } from "@fosolhat/api-client/fetch";
import { useTranslations } from "next-intl";
import { useState, useTransition } from "react";
import { acceptInvitation, declineInvitation } from "@/organizations/actions";

type Organization = Schema<"OrganizationDto">;
type MyInvitation = Schema<"MyInvitationDto">;

interface InvitationListProps {
  invitations: MyInvitation[];
  /** Called with the business the buyer just joined. */
  onJoined: (organization: Organization) => void;
}

/** Businesses that invited the buyer to order with them as staff. The buyer joins one or says no. */
export function InvitationList({ invitations, onJoined }: InvitationListProps) {
  const t = useTranslations();
  const [waiting, setWaiting] = useState(invitations);
  const [errorCode, setErrorCode] = useState<string | null>(null);
  const [isSaving, startTransition] = useTransition();

  function accept(invitationId: string) {
    startTransition(async () => {
      const result = await acceptInvitation(invitationId);
      setErrorCode(result.errorCode);
      if (result.organization !== null) {
        onJoined(result.organization);
      }
    });
  }

  function decline(invitationId: string) {
    startTransition(async () => {
      const error = await declineInvitation(invitationId);
      setErrorCode(error);
      if (error === null) {
        setWaiting((current) => current.filter((invitation) => invitation.id !== invitationId));
      }
    });
  }

  if (waiting.length === 0) {
    return null;
  }

  const errorMessage = errorCode === null ? null : t.has(`Errors.${errorCode}`) ? t(`Errors.${errorCode}`) : t("Errors.unknown");

  return (
    <section className="rounded-lg border border-primary bg-primary-light/30 p-6 shadow-sm">
      <h2 className="text-lg font-bold">{t("Organization.invitedTitle")}</h2>
      <p className="mt-1 text-sm text-text-secondary">{t("Organization.invitedIntro")}</p>

      <ul className="mt-4 divide-y divide-border-light">
        {waiting.map((invitation) => (
          <li key={invitation.id} className="flex flex-wrap items-center justify-between gap-3 py-3">
            <div>
              <p className="font-medium">{invitation.organizationName}</p>
              <p className="text-sm text-text-secondary">
                {t(`Organization.types.${invitation.organizationType}`)} · {invitation.area}
              </p>
            </div>
            <div className="flex gap-2">
              <button
                type="button"
                disabled={isSaving}
                onClick={() => decline(invitation.id)}
                className="rounded-md border border-border px-3 py-1.5 text-sm font-semibold transition-colors duration-200 hover:bg-surface-secondary disabled:opacity-60"
              >
                {t("Organization.decline")}
              </button>
              <button
                type="button"
                disabled={isSaving}
                onClick={() => accept(invitation.id)}
                className="rounded-md bg-primary px-4 py-1.5 text-sm font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover disabled:opacity-60"
              >
                {t("Organization.join")}
              </button>
            </div>
          </li>
        ))}
      </ul>

      {errorMessage && (
        <p role="alert" className="mt-3 rounded-md bg-danger/10 p-3 text-sm text-danger">
          {errorMessage}
        </p>
      )}
    </section>
  );
}
