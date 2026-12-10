import { getFormatter, getTranslations, setRequestLocale } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { Notice } from "@/components/Notice";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { Link, redirect } from "@/i18n/navigation";
import { apiClient, bearer } from "@/lib/api";
import { takaFormat } from "@/lib/money";

/**
 * Where bKash and Nagad send the buyer back to: /wallet/top-up?id=<our top-up id>&status=...
 * The page asks the API to check the payment with the provider; the address alone proves nothing.
 */
export default async function TopUpReturnPage({ params, searchParams }: PageProps<"/[locale]/wallet/top-up">) {
  const { locale } = await params;
  setRequestLocale(locale);

  return (
    <Container className="py-10 sm:py-14">
      <div className="mx-auto max-w-xl">
        <Suspense fallback={<div className="h-64 animate-pulse rounded-lg bg-surface-secondary" />}>
          <TopUpResult locale={locale} searchParams={searchParams} />
        </Suspense>
      </div>
    </Container>
  );
}

type SearchParams = Promise<Record<string, string | string[] | undefined>>;

function firstValue(value: string | string[] | undefined): string {
  if (Array.isArray(value)) {
    return value[0] ?? "";
  }
  return value ?? "";
}

async function TopUpResult({ locale, searchParams }: { locale: string; searchParams: SearchParams }) {
  const t = await getTranslations("Wallet.topUp");
  const format = await getFormatter();
  const query = await searchParams;

  // Our id is a 36-character GUID. Some providers add their own "?..." straight after it, so only the start counts.
  const topUpId = firstValue(query.id).slice(0, 36);
  // bKash says "status", Nagad "status" too; anything else (or nothing) is fine, the API asks the provider.
  const returnedStatus = firstValue(query.status).slice(0, 50) || null;

  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return redirect({ href: "/login", locale });
  }

  const { data: topUp, response } = await apiClient.POST("/wallet/top-ups/{topUpId}/confirm", {
    params: { path: { topUpId } },
    body: { returnedStatus },
    headers: bearer(accessToken),
  });

  if (response.status === 401) {
    return redirect({ href: "/login", locale });
  }

  // 503 (the provider isn't answering) or 409 (checked at the same moment): the job finishes it within minutes.
  if (response.status === 503 || response.status === 409) {
    return <Result tone="waiting" title={t("checkingTitle")} text={t("checkingText")} />;
  }
  if (topUp === undefined) {
    return <Notice text={t("notFound")} />;
  }

  const amount = format.number(topUp.amount, takaFormat(topUp.amount));
  const provider = t(`provider.${topUp.provider}`);

  if (topUp.status === "Completed") {
    return (
      <Result
        tone="success"
        title={t("paidTitle", { amount })}
        text={t("paidText", { provider, transactionId: topUp.transactionId ?? "" })}
      />
    );
  }
  if (topUp.status === "Cancelled") {
    return <Result tone="neutral" title={t("cancelledTitle")} text={t("cancelledText")} />;
  }
  if (topUp.status === "Failed") {
    return <Result tone="error" title={t("failedTitle")} text={t("failedText", { provider })} />;
  }
  return <Result tone="waiting" title={t("checkingTitle")} text={t("checkingText")} />;
}

const toneClass = {
  success: "border-primary bg-primary-light text-primary-dark",
  waiting: "border-border bg-surface",
  neutral: "border-border bg-surface",
  error: "border-danger bg-surface text-danger",
};

/** The outcome, with a way back to the wallet. */
async function Result({ tone, title, text }: { tone: keyof typeof toneClass; title: string; text: string }) {
  const t = await getTranslations("Wallet.topUp");
  return (
    <div className={`space-y-4 rounded-lg border p-6 shadow-sm ${toneClass[tone]}`}>
      <h1 className="font-display text-3xl font-bold">{title}</h1>
      <p className="text-lg text-text-primary">{text}</p>
      <Link
        href="/wallet"
        className="inline-block rounded-md bg-primary px-6 py-3 font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover"
      >
        {t("backToWallet")}
      </Link>
    </div>
  );
}
