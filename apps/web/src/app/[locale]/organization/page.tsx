import { getTranslations, setRequestLocale } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { Notice } from "@/components/Notice";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { redirect } from "@/i18n/navigation";
import { apiClient, bearer } from "@/lib/api";
import { loadMyInvitations, loadMyOrganization } from "@/organizations/load";
import { OrganizationManager } from "./OrganizationManager";

/** The buyer's business or household: set it up the first time, later see and change it and its staff. */
export default async function OrganizationPage({ params }: PageProps<"/[locale]/organization">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("Organization");

  return (
    <Container className="py-10 sm:py-14">
      <div className="mx-auto max-w-2xl">
        <h1 className="font-display text-4xl leading-tight font-bold text-primary-dark">{t("title")}</h1>
        {/* Who is logged in is known only per request (cookie), so this part streams in. */}
        <Suspense fallback={<div className="mt-8 h-96 animate-pulse rounded-lg bg-surface-secondary" />}>
          <MyOrganization locale={locale} />
        </Suspense>
      </div>
    </Container>
  );
}

async function MyOrganization({ locale }: { locale: string }) {
  const t = await getTranslations("Organization");

  // proxy.ts has already renewed an expired access token, so no access cookie means "not logged in".
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return redirect({ href: "/login", locale });
  }

  const result = await loadMyOrganization(accessToken);
  if (result.kind === "loggedOut") {
    return redirect({ href: "/login", locale });
  }
  if (result.kind === "notABuyer") {
    return <Notice text={t("notABuyer")} />;
  }
  if (result.kind === "error") {
    return <Notice text={t("loadError")} />;
  }

  // The buyer's own number is the usual contact phone, so the set-up form starts with it.
  const { data: user } = await apiClient.GET("/auth/me", { headers: bearer(accessToken) });
  // Someone without a business may have been invited to join one: they choose before setting up their own.
  const invitations = result.kind === "none" ? await loadMyInvitations(accessToken) : [];

  return (
    <OrganizationManager
      initialOrganization={result.kind === "found" ? result.organization : null}
      myPhoneNumber={user?.phoneNumber ?? ""}
      invitations={invitations}
    />
  );
}
