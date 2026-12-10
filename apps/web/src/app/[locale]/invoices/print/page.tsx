import { getFormatter, getTranslations, setRequestLocale } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { Notice } from "@/components/Notice";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { Link, redirect } from "@/i18n/navigation";
import { apiClient, bearer } from "@/lib/api";
import { takaFormat } from "@/lib/money";
import { PrintButton } from "./PrintButton";

/**
 * One invoice laid out like a paper invoice, to print or save as PDF from the browser.
 * The id is in the query (/invoices/print?id=...), so the page shell is the same for every invoice.
 */
export default async function PrintInvoicePage({ params, searchParams }: PageProps<"/[locale]/invoices/print">) {
  const { locale } = await params;
  setRequestLocale(locale);

  return (
    <Container className="py-10 print:p-0">
      <div className="mx-auto max-w-3xl">
        <Suspense fallback={<div className="h-96 animate-pulse rounded-lg bg-surface-secondary" />}>
          <InvoiceDocument locale={locale} searchParams={searchParams} />
        </Suspense>
      </div>
    </Container>
  );
}

async function InvoiceDocument({
  locale,
  searchParams,
}: {
  locale: string;
  searchParams: Promise<Record<string, string | string[] | undefined>>;
}) {
  const { id } = await searchParams;
  const invoiceId = typeof id === "string" ? id : "";
  const t = await getTranslations("Invoices");
  const tWallet = await getTranslations("Wallet");
  const tHeader = await getTranslations("Header");
  const format = await getFormatter();

  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return redirect({ href: "/login", locale });
  }
  if (invoiceId === "") {
    return <Notice text={t("print.notFound")} />;
  }

  const { data: document, response } = await apiClient.GET("/invoices/{invoiceId}", {
    params: { path: { invoiceId } },
    headers: bearer(accessToken),
  });
  if (response.status === 401) {
    return redirect({ href: "/login", locale });
  }
  if (document === undefined) {
    return <Notice text={t("print.notFound")} />;
  }

  const invoice = document.invoice;
  const status = invoice.isOverdue ? "Overdue" : invoice.status;
  const taka = (amount: number) => format.number(amount, takaFormat(amount));
  const day = (date: string) => format.dateTime(new Date(date), { day: "numeric", month: "long", year: "numeric" });

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3 print:hidden">
        <Link href="/invoices" className="text-sm font-semibold text-primary hover:underline">
          ← {t("title")}
        </Link>
        <PrintButton label={t("print.button")} />
      </div>

      <article className="rounded-lg border border-border bg-surface p-8 shadow-sm print:border-0 print:p-0 print:shadow-none">
        <header className="flex flex-wrap items-start justify-between gap-4 border-b border-border pb-6">
          <div>
            <p className="font-display text-3xl font-bold text-primary-dark">{tHeader("logo")}</p>
            <p className="text-sm text-text-secondary">{t("print.tagline")}</p>
          </div>
          <div className="text-right">
            <p className="text-2xl font-bold">{t("print.heading")}</p>
            <p className="font-medium">{invoice.number}</p>
            <p className="text-sm text-text-secondary">{t(`status.${status}`)}</p>
          </div>
        </header>

        <section className="grid gap-6 py-6 sm:grid-cols-2">
          <div>
            <p className="text-sm font-semibold text-text-secondary">{t("print.billTo")}</p>
            <p className="mt-1 font-bold">{document.organizationName}</p>
            <p>{document.deliveryAddress}</p>
            <p>{document.area}</p>
            <p>{document.contactPhone}</p>
          </div>
          <dl className="grid grid-cols-2 gap-x-4 gap-y-1 text-sm sm:text-right">
            <dt className="text-text-secondary">{t("print.period")}</dt>
            <dd>{t("week", { from: day(invoice.periodStart), to: day(invoice.periodEnd) })}</dd>
            <dt className="text-text-secondary">{t("print.issued")}</dt>
            <dd>{day(invoice.issuedAt)}</dd>
            <dt className="text-text-secondary">{t("print.due")}</dt>
            <dd className="font-semibold">{day(invoice.dueDate)}</dd>
          </dl>
        </section>

        <table className="w-full text-sm">
          <thead>
            <tr className="border-y border-border text-left text-text-secondary">
              <th className="py-2 font-semibold">{t("print.date")}</th>
              <th className="py-2 font-semibold">{t("print.description")}</th>
              <th className="py-2 text-right font-semibold">{t("print.amount")}</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-border-light">
            {invoice.lines.map((line) => (
              <tr key={line.journalId}>
                <td className="py-2 pr-3 whitespace-nowrap">{day(line.date)}</td>
                <td className="py-2 pr-3">
                  {tWallet(`type.${line.type}`)} · {line.description}
                </td>
                <td className="py-2 text-right whitespace-nowrap">
                  {line.amount > 0 ? "+" : "−"}
                  {taka(Math.abs(line.amount))}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {invoice.lines.length === 0 && <p className="py-3 text-sm text-text-secondary">{t("print.noLines")}</p>}

        <dl className="mt-6 ml-auto grid max-w-sm grid-cols-2 gap-y-1 text-sm">
          <dt className="text-text-secondary">{t("openingBalance")}</dt>
          <dd className="text-right">{taka(invoice.openingBalance)}</dd>
          <dt className="text-text-secondary">{t("charges")}</dt>
          <dd className="text-right">−{taka(invoice.charges)}</dd>
          <dt className="text-text-secondary">{t("paymentsAndCredits")}</dt>
          <dd className="text-right">+{taka(invoice.paymentsAndCredits)}</dd>
          <dt className="text-text-secondary">{t("closingBalance")}</dt>
          <dd className="text-right">{taka(invoice.closingBalance)}</dd>
          <dt className="border-t border-border pt-2 text-base font-bold">{t("print.amountDue")}</dt>
          <dd className="border-t border-border pt-2 text-right text-base font-bold">{taka(invoice.amountDue)}</dd>
        </dl>

        <p className="mt-8 border-t border-border pt-4 text-sm text-text-secondary">
          {invoice.status === "Paid" && invoice.paidAt
            ? t("paidOn", { date: day(invoice.paidAt) })
            : t("print.howToPay")}
        </p>
      </article>
    </div>
  );
}
