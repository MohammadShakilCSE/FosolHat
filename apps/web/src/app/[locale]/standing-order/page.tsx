import { getTranslations, setRequestLocale } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { Notice } from "@/components/Notice";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { Link, redirect } from "@/i18n/navigation";
import { apiClient, bearer } from "@/lib/api";
import { StandingOrderManager } from "./StandingOrderManager";

/** The buyer's standing order: what is ordered for them every week, with pause, resume and delete. */
export default async function StandingOrderPage({ params }: PageProps<"/[locale]/standing-order">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("StandingOrder");

  return (
    <Container className="py-10 sm:py-14">
      <div className="mx-auto max-w-2xl">
        <h1 className="font-display text-4xl leading-tight font-bold text-primary-dark">{t("title")}</h1>
        <p className="mt-3 text-lg text-text-secondary">{t("intro")}</p>
        {/* Who is logged in is known only per request (cookie), so this part streams in. */}
        <Suspense fallback={<div className="mt-8 h-64 animate-pulse rounded-lg bg-surface-secondary" />}>
          <MyStandingOrder locale={locale} />
        </Suspense>
      </div>
    </Container>
  );
}

async function MyStandingOrder({ locale }: { locale: string }) {
  const t = await getTranslations("StandingOrder");

  // proxy.ts has already renewed an expired access token, so no access cookie means "not logged in".
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return redirect({ href: "/login", locale });
  }

  const { data, response } = await apiClient.GET("/standing-order", { headers: bearer(accessToken) });

  if (response.status === 401) {
    return redirect({ href: "/login", locale });
  }
  if (response.status === 403) {
    return <Notice text={t("notABuyer")} />;
  }

  // 404 = no standing order yet; 409 = no business set up yet. Both start from the order page.
  if (response.status === 404 || response.status === 409) {
    return (
      <div className="mt-8 space-y-4 rounded-lg border border-border bg-surface p-6 shadow-sm">
        <p className="text-lg">{t("none")}</p>
        <Link
          href="/order"
          className="inline-block rounded-md bg-primary px-6 py-3 font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover"
        >
          {t("goToOrder")}
        </Link>
      </div>
    );
  }

  if (data === undefined) {
    return <Notice text={t("loadError")} />;
  }

  return <StandingOrderManager initialStandingOrder={data} />;
}
