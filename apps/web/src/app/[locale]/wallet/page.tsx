import { getFormatter, getTranslations, setRequestLocale } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { Notice } from "@/components/Notice";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { Link, redirect } from "@/i18n/navigation";
import { apiClient, bearer } from "@/lib/api";
import { takaFormat } from "@/lib/money";
import { AddMoneyForm } from "./AddMoneyForm";

/** The buyer's wallet: what they paid us, what their deliveries cost, and the balance. */
export default async function WalletPage({ params }: PageProps<"/[locale]/wallet">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("Wallet");

  return (
    <Container className="py-10 sm:py-14">
      <div className="mx-auto max-w-2xl">
        <h1 className="font-display text-4xl leading-tight font-bold text-primary-dark">{t("title")}</h1>
        <p className="mt-3 text-lg text-text-secondary">{t("intro")}</p>
        {/* Who is logged in is known only per request (cookie), so this part streams in. */}
        <Suspense fallback={<div className="mt-8 h-64 animate-pulse rounded-lg bg-surface-secondary" />}>
          <MyWallet locale={locale} />
        </Suspense>
      </div>
    </Container>
  );
}

async function MyWallet({ locale }: { locale: string }) {
  const t = await getTranslations("Wallet");
  const format = await getFormatter();

  // proxy.ts has already renewed an expired access token, so no access cookie means "not logged in".
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return redirect({ href: "/login", locale });
  }

  const { data: wallet, response } = await apiClient.GET("/wallet", { headers: bearer(accessToken) });

  if (response.status === 401) {
    return redirect({ href: "/login", locale });
  }
  if (response.status === 403) {
    return <Notice text={t("notABuyer")} />;
  }
  // 404 = no business or household set up yet, so there is no wallet either.
  if (response.status === 404) {
    return (
      <div className="mt-8 space-y-4 rounded-lg border border-border bg-surface p-6 shadow-sm">
        <p className="text-lg">{t("noOrganization")}</p>
        <Link
          href="/organization"
          className="inline-block rounded-md bg-primary px-6 py-3 font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover"
        >
          {t("setUp")}
        </Link>
      </div>
    );
  }
  if (wallet === undefined) {
    return <Notice text={t("loadError")} />;
  }

  const owes = wallet.balance < 0;

  // Which online payment methods are switched on (none: the "Add money" box is hidden).
  const { data: topUpOptions } = await apiClient.GET("/wallet/top-ups/options", { headers: bearer(accessToken) });
  const canPayOnline = topUpOptions !== undefined && topUpOptions.providers.length > 0;

  return (
    <div className="mt-8 space-y-6">
      <section className="rounded-lg border border-border bg-surface p-6 shadow-sm">
        <p className="text-sm text-text-secondary">{owes ? t("youOwe") : t("balance")}</p>
        <p className={`mt-1 text-4xl font-bold ${owes ? "text-danger" : "text-primary-dark"}`}>
          {format.number(Math.abs(wallet.balance), takaFormat(Math.abs(wallet.balance)))}
        </p>
        <p className="mt-3 text-text-secondary">
          {owes ? (canPayOnline ? t("howToPayOnline") : t("howToPay")) : t("balanceHint")}
        </p>
      </section>

      {wallet.terms.terms === "Credit" && (
        <section className="rounded-lg border border-border bg-surface p-6 shadow-sm">
          <h2 className="text-lg font-bold">{t("credit.title")}</h2>
          <p className="mt-2 text-text-secondary">
            {t("credit.terms", {
              days: format.number(wallet.terms.paymentDays),
              limit: format.number(wallet.terms.creditLimit, takaFormat(wallet.terms.creditLimit)),
            })}
          </p>
          <p className="mt-3">
            {t("credit.available")}{" "}
            <span className="font-bold text-primary-dark">
              {format.number(wallet.terms.availableCredit ?? 0, takaFormat(wallet.terms.availableCredit ?? 0))}
            </span>
          </p>
          {wallet.terms.hasOverdueInvoice && (
            <p className="mt-3 rounded-md bg-danger/10 p-3 font-medium text-danger">{t("credit.overdue")}</p>
          )}
          <Link href="/invoices" className="mt-4 inline-block font-semibold text-primary hover:underline">
            {t("credit.seeInvoices")}
          </Link>
        </section>
      )}

      {canPayOnline && (
        <AddMoneyForm
          providers={topUpOptions.providers}
          minAmount={topUpOptions.minAmount}
          maxAmount={topUpOptions.maxAmount}
          amountOwed={owes ? -wallet.balance : 0}
        />
      )}

      <section className="rounded-lg border border-border bg-surface p-6 shadow-sm">
        <h2 className="text-lg font-bold">{t("history")}</h2>
        {wallet.entries.length === 0 ? (
          <p className="mt-3 text-text-secondary">{t("noEntries")}</p>
        ) : (
          <ul className="mt-3 divide-y divide-border-light">
            {wallet.entries.map((entry) => (
              <li key={entry.journalId} className="flex items-center justify-between gap-4 py-3">
                <div>
                  <p className="font-medium">{t(`type.${entry.type}`)}</p>
                  <p className="text-sm text-text-secondary">
                    {entry.description} ·{" "}
                    {format.dateTime(new Date(entry.createdAt), { day: "numeric", month: "long", year: "numeric" })}
                  </p>
                </div>
                <span className={`font-semibold whitespace-nowrap ${entry.amount < 0 ? "text-text-primary" : "text-primary"}`}>
                  {entry.amount > 0 ? "+" : "−"}
                  {format.number(Math.abs(entry.amount), takaFormat(Math.abs(entry.amount)))}
                </span>
              </li>
            ))}
          </ul>
        )}
      </section>
    </div>
  );
}
