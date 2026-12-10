import { getFormatter, getTranslations, setRequestLocale } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { Notice } from "@/components/Notice";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { Link, redirect } from "@/i18n/navigation";
import { apiClient, bearer } from "@/lib/api";
import { takaFormat } from "@/lib/money";

/** Weekly invoices for buyers who pay on credit. */
export default async function InvoicesPage({ params }: PageProps<"/[locale]/invoices">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("Invoices");

  return (
    <Container className="py-10 sm:py-14">
      <div className="mx-auto max-w-2xl">
        <Link href="/wallet" className="text-sm font-semibold text-primary hover:underline">
          ← {t("backToWallet")}
        </Link>
        <h1 className="mt-3 font-display text-4xl leading-tight font-bold text-primary-dark">{t("title")}</h1>
        <p className="mt-3 text-lg text-text-secondary">{t("intro")}</p>
        {/* Who is logged in is known only per request (cookie), so this part streams in. */}
        <Suspense fallback={<div className="mt-8 h-64 animate-pulse rounded-lg bg-surface-secondary" />}>
          <MyInvoices locale={locale} />
        </Suspense>
      </div>
    </Container>
  );
}

async function MyInvoices({ locale }: { locale: string }) {
  const t = await getTranslations("Invoices");
  const tWallet = await getTranslations("Wallet");
  const format = await getFormatter();

  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return redirect({ href: "/login", locale });
  }

  const { data: invoices, response } = await apiClient.GET("/invoices", { headers: bearer(accessToken) });

  if (response.status === 401) {
    return redirect({ href: "/login", locale });
  }
  if (response.status === 403) {
    return <Notice text={tWallet("notABuyer")} />;
  }
  if (response.status === 404) {
    return <Notice text={tWallet("noOrganization")} />;
  }
  if (invoices === undefined) {
    return <Notice text={t("loadError")} />;
  }
  if (invoices.length === 0) {
    return <Notice text={t("none")} />;
  }

  const taka = (amount: number) => format.number(amount, takaFormat(amount));
  const day = (date: string) => format.dateTime(new Date(date), { day: "numeric", month: "long", year: "numeric" });

  return (
    <ul className="mt-8 space-y-4">
      {invoices.map((invoice) => {
        const status = invoice.isOverdue ? "Overdue" : invoice.status;
        const badgeColor =
          status === "Paid"
            ? "bg-primary/10 text-primary"
            : status === "Overdue"
              ? "bg-danger/10 text-danger"
              : "bg-surface-secondary text-text-secondary";

        return (
          <li key={invoice.id} className="rounded-lg border border-border bg-surface p-6 shadow-sm">
            <div className="flex flex-wrap items-start justify-between gap-3">
              <div>
                <p className="font-bold">{invoice.number}</p>
                <p className="text-sm text-text-secondary">
                  {t("week", { from: day(invoice.periodStart), to: day(invoice.periodEnd) })}
                </p>
              </div>
              <span className={`rounded-full px-3 py-1 text-sm font-semibold ${badgeColor}`}>{t(`status.${status}`)}</span>
            </div>

            <dl className="mt-4 grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
              <dt className="text-text-secondary">{t("openingBalance")}</dt>
              <dd className="text-right">{taka(invoice.openingBalance)}</dd>
              <dt className="text-text-secondary">{t("charges")}</dt>
              <dd className="text-right">−{taka(invoice.charges)}</dd>
              <dt className="text-text-secondary">{t("paymentsAndCredits")}</dt>
              <dd className="text-right">+{taka(invoice.paymentsAndCredits)}</dd>
              <dt className="text-text-secondary">{t("closingBalance")}</dt>
              <dd className="text-right font-semibold">{taka(invoice.closingBalance)}</dd>
            </dl>

            {invoice.amountDue > 0 && (
              <p className={`mt-4 font-semibold ${status === "Overdue" ? "text-danger" : "text-primary-dark"}`}>
                {status === "Paid"
                  ? t("paidOn", { date: day(invoice.paidAt ?? invoice.issuedAt) })
                  : t("amountDue", { amount: taka(invoice.amountDue), date: day(invoice.dueDate) })}
              </p>
            )}

            <Link
              href={{ pathname: "/invoices/print", query: { id: invoice.id } }}
              className="mt-4 inline-block text-sm font-semibold text-primary hover:underline"
            >
              {t("printLink")}
            </Link>

            {invoice.lines.length > 0 && (
              <details className="mt-4">
                <summary className="cursor-pointer text-sm font-semibold text-primary">
                  {t("showLines", { count: invoice.lines.length })}
                </summary>
                <ul className="mt-2 divide-y divide-border-light text-sm">
                  {invoice.lines.map((line) => (
                    <li key={line.journalId} className="flex items-center justify-between gap-4 py-2">
                      <div>
                        <p className="font-medium">{tWallet(`type.${line.type}`)}</p>
                        <p className="text-text-secondary">
                          {line.description} · {day(line.date)}
                        </p>
                      </div>
                      <span className="whitespace-nowrap">
                        {line.amount > 0 ? "+" : "−"}
                        {taka(Math.abs(line.amount))}
                      </span>
                    </li>
                  ))}
                </ul>
              </details>
            )}
          </li>
        );
      })}
    </ul>
  );
}
