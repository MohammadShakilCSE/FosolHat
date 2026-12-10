"use client";

import type { Schema } from "@fosolhat/api-client/fetch";
import { useTranslations } from "next-intl";
import { useState } from "react";
import { Link } from "@/i18n/navigation";
import { OrganizationForm } from "./OrganizationForm";
import { InvitationList } from "./InvitationList";
import { StaffList } from "./StaffList";

type Organization = Schema<"OrganizationDto">;
type MyInvitation = Schema<"MyInvitationDto">;

interface OrganizationManagerProps {
  /** null = the buyer hasn't set one up yet: show the set-up form. */
  initialOrganization: Organization | null;
  /** The logged-in buyer's phone number, suggested as the contact phone. */
  myPhoneNumber: string;
  /** Businesses that invited this buyer to join as staff (only loaded when they have no business yet). */
  invitations: MyInvitation[];
}

/**
 * Without an organization: the set-up form. With one: its details (the owner can edit them) and its members
 * (the owner adds and removes staff). Every change comes back from the API as the whole organization.
 */
export function OrganizationManager({ initialOrganization, myPhoneNumber, invitations }: OrganizationManagerProps) {
  const t = useTranslations("Organization");
  const [organization, setOrganization] = useState<Organization | null>(initialOrganization);
  const [editing, setEditing] = useState(false);

  if (organization === null) {
    return (
      <div className="mt-6 space-y-6">
        {invitations.length > 0 && <InvitationList invitations={invitations} onJoined={setOrganization} />}
        <p className="text-lg text-text-secondary">{t("setUpIntro")}</p>
        <OrganizationForm
          mode="create"
          initialValues={{ name: "", type: "Restaurant", contactPhone: myPhoneNumber, deliveryAddress: "", area: "" }}
          onSaved={setOrganization}
        />
      </div>
    );
  }

  const isOwner = organization.myRole === "Owner";

  return (
    <div className="mt-6 space-y-6">
      {editing ? (
        <OrganizationForm
          mode="edit"
          initialValues={organization}
          onSaved={(saved) => {
            setOrganization(saved);
            setEditing(false);
          }}
          onCancel={() => setEditing(false)}
        />
      ) : (
        <section className="rounded-lg border border-border bg-surface p-6 shadow-sm">
          <div className="flex items-start justify-between gap-4">
            <div>
              <h2 className="text-2xl font-bold">{organization.name}</h2>
              <p className="text-text-secondary">{t(`types.${organization.type}`)}</p>
            </div>
            {isOwner && (
              <button
                type="button"
                onClick={() => setEditing(true)}
                className="rounded-md border border-border px-4 py-2 text-sm font-semibold transition-colors duration-200 hover:bg-surface-secondary"
              >
                {t("edit")}
              </button>
            )}
          </div>

          <dl className="mt-4 divide-y divide-border-light">
            <Row label={t("contactPhone")} value={organization.contactPhone} />
            <Row label={t("deliveryAddress")} value={organization.deliveryAddress} />
            <Row label={t("area")} value={organization.area} />
            <Row label={t("prices")} value={t(`markets.${organization.market}`)} />
          </dl>
        </section>
      )}

      <StaffList organization={organization} isOwner={isOwner} onChanged={setOrganization} onLeft={() => setOrganization(null)} />

      <Link
        href="/order"
        className="block w-full rounded-md bg-primary px-4 py-3 text-center font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover"
      >
        {t("startOrdering")}
      </Link>
    </div>
  );
}

function Row({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex justify-between gap-4 py-2.5">
      <dt className="shrink-0 text-text-secondary">{label}</dt>
      <dd className="text-right font-medium">{value}</dd>
    </div>
  );
}
