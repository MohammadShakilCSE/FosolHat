import { getTranslations, setRequestLocale } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { Notice } from "@/components/Notice";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { Link, redirect } from "@/i18n/navigation";
import { apiClient, bearer } from "@/lib/api";
import { loadMyOrganization } from "@/organizations/load";
import { OrderForm } from "./OrderForm";

/** The logged-in buyer's order for this week: pick products and quantities until the cut-off. */
export default async function OrderPage({ params }: PageProps<"/[locale]/order">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("Order");

  return (
    <Container className="py-10 sm:py-14">
      <div className="mb-8 max-w-2xl">
        <h1 className="font-display text-4xl leading-tight font-bold text-primary-dark">{t("title")}</h1>
        <p className="mt-3 text-lg text-text-secondary">{t("intro")}</p>
      </div>

      {/* Who is logged in is known only per request (cookie), and prices change weekly, so this part streams in. */}
      <Suspense fallback={<div className="h-96 animate-pulse rounded-lg bg-surface-secondary" />}>
        <ThisWeeksOrder locale={locale} />
      </Suspense>
    </Container>
  );
}

async function ThisWeeksOrder({ locale }: { locale: string }) {
  const t = await getTranslations("Order");

  // proxy.ts has already renewed an expired access token, so no access cookie means "not logged in".
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return redirect({ href: "/login", locale });
  }

  // Orders belong to the buyer's business or household: they set it up first, so we know where to deliver.
  const myOrganization = await loadMyOrganization(accessToken);
  if (myOrganization.kind === "loggedOut") {
    return redirect({ href: "/login", locale });
  }
  if (myOrganization.kind === "notABuyer") {
    return <Notice text={t("notABuyer")} />;
  }
  if (myOrganization.kind === "error") {
    return <Notice text={t("loadError")} />;
  }
  if (myOrganization.kind === "none") {
    return (
      <div className="max-w-xl space-y-4 rounded-lg border border-border bg-surface p-6 shadow-sm">
        <p className="text-lg">{t("setUpFirst")}</p>
        <Link
          href="/organization"
          className="inline-block rounded-md bg-primary px-6 py-3 font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover"
        >
          {t("setUpButton")}
        </Link>
      </div>
    );
  }
  const organization = myOrganization.organization;

  // The cycle taking orders with the earliest cut-off, like the produce list.
  const cycles = await apiClient.GET("/cycles/current");
  if (cycles.data === undefined) {
    return <Notice text={t("loadError")} />;
  }

  const cycle = cycles.data[0];
  if (cycle === undefined) {
    return <Notice text={t("noCycle")} />;
  }

  // The organization's market decides the prices (Dhaka, or HubLocal near a village hub).
  const catalog = await apiClient.GET("/catalog", {
    params: { query: { cycleId: cycle.id, market: organization.market } },
  });
  if (catalog.data === undefined) {
    return <Notice text={t("loadError")} />;
  }
  if (catalog.data.length === 0) {
    return <Notice text={t("pricesNotYet")} />;
  }

  const orders = await apiClient.GET("/orders", {
    params: { query: { cycleId: cycle.id } },
    headers: bearer(accessToken),
  });
  if (orders.data === undefined) {
    return <Notice text={t("loadError")} />;
  }

  return (
    <OrderForm
      organizationName={organization.name}
      cycleId={cycle.id}
      cutoffAt={cycle.cutoffAt}
      categories={catalog.data}
      initialOrder={orders.data[0] ?? null}
    />
  );
}
