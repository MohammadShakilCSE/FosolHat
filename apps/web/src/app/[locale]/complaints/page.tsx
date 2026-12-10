import { getFormatter, getLocale, getTranslations, setRequestLocale } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { Notice } from "@/components/Notice";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { Link, redirect } from "@/i18n/navigation";
import { apiClient, bearer } from "@/lib/api";
import { takaFormat } from "@/lib/money";
import { ReportProblemForm } from "./ReportProblemForm";

/** Report a problem with a delivered product (within 24 hours), and see what happened to earlier reports. */
export default async function ComplaintsPage({ params }: PageProps<"/[locale]/complaints">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("Complaints");

  return (
    <Container className="py-10 sm:py-14">
      <div className="mx-auto max-w-2xl">
        <h1 className="font-display text-4xl leading-tight font-bold text-primary-dark">{t("title")}</h1>
        <p className="mt-3 text-lg text-text-secondary">{t("intro")}</p>
        {/* Who is logged in is known only per request (cookie), so this part streams in. */}
        <Suspense fallback={<div className="mt-8 h-64 animate-pulse rounded-lg bg-surface-secondary" />}>
          <MyComplaints locale={locale} />
        </Suspense>
      </div>
    </Container>
  );
}

async function MyComplaints({ locale }: { locale: string }) {
  const t = await getTranslations();
  const format = await getFormatter();
  const language = await getLocale();

  // proxy.ts has already renewed an expired access token, so no access cookie means "not logged in".
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return redirect({ href: "/login", locale });
  }

  const deliveriesResult = await apiClient.GET("/complaints/deliveries", { headers: bearer(accessToken) });
  const status = deliveriesResult.response.status;
  if (status === 401) {
    return redirect({ href: "/login", locale });
  }
  if (status === 403) {
    return <Notice text={t("Complaints.notABuyer")} />;
  }
  if (status === 404) {
    return (
      <div className="mt-8 space-y-4 rounded-lg border border-border bg-surface p-6 shadow-sm">
        <p className="text-lg">{t("Complaints.noOrganization")}</p>
        <Link href="/organization" className="inline-block font-semibold text-primary underline">
          {t("Wallet.setUp")}
        </Link>
      </div>
    );
  }

  const { data: complaints } = await apiClient.GET("/complaints", { headers: bearer(accessToken) });
  const deliveries = deliveriesResult.data;
  if (deliveries === undefined || complaints === undefined) {
    return <Notice text={t("Complaints.loadError")} />;
  }

  const dateTime = { day: "numeric", month: "long", hour: "numeric", minute: "2-digit" } as const;
  const productName = (nameBn: string, nameEn: string) => (language === "bn" ? nameBn : nameEn);

  return (
    <div className="mt-8 space-y-6">
      <section className="space-y-4">
        <h2 className="text-lg font-bold">{t("Complaints.recentDeliveries")}</h2>
        {deliveries.length === 0 && <Notice text={t("Complaints.noDeliveries")} />}
        {deliveries.map((delivery) => (
          <div key={delivery.deliveryId} className="rounded-lg border border-border bg-surface p-5 shadow-sm">
            <p className="font-semibold">
              {t("Complaints.deliveredOn", { date: format.dateTime(new Date(delivery.deliveredAt), dateTime) })}
            </p>
            <p className="text-sm text-text-secondary">
              {delivery.canComplain
                ? t("Complaints.until", { date: format.dateTime(new Date(delivery.complaintDeadline), dateTime) })
                : t("Complaints.tooLate")}
            </p>
            <ul className="mt-3 divide-y divide-border-light">
              {delivery.lines.map((line) => (
                <li key={line.productId} className="flex flex-wrap items-center justify-between gap-3 py-2.5">
                  <span>
                    {productName(line.productNameBn, line.productNameEn)} · {format.number(line.acceptedQuantity)}{" "}
                    {t(`UnitShort.${line.unit}`)}
                  </span>
                  {line.alreadyReported ? (
                    <span className="text-sm text-text-secondary">{t("Complaints.reported")}</span>
                  ) : (
                    delivery.canComplain &&
                    line.acceptedQuantity > 0 && (
                      <ReportProblemForm
                        deliveryId={delivery.deliveryId}
                        productId={line.productId}
                        productName={productName(line.productNameBn, line.productNameEn)}
                        unit={line.unit}
                        acceptedQuantity={line.acceptedQuantity}
                      />
                    )
                  )}
                </li>
              ))}
            </ul>
          </div>
        ))}
      </section>

      <section className="rounded-lg border border-border bg-surface p-6 shadow-sm">
        <h2 className="text-lg font-bold">{t("Complaints.myComplaints")}</h2>
        {complaints.length === 0 ? (
          <p className="mt-3 text-text-secondary">{t("Complaints.none")}</p>
        ) : (
          <ul className="mt-3 divide-y divide-border-light">
            {complaints.map((complaint) => (
              <li key={complaint.id} className="space-y-1 py-3">
                <div className="flex items-center justify-between gap-4">
                  <span className="font-medium">
                    {productName(complaint.productNameBn, complaint.productNameEn)} · {format.number(complaint.quantity)}{" "}
                    {t(`UnitShort.${complaint.unit}`)}
                  </span>
                  <span
                    className={`text-sm font-semibold whitespace-nowrap ${
                      complaint.status === "Credited"
                        ? "text-primary"
                        : complaint.status === "Rejected"
                          ? "text-danger"
                          : "text-accent-dark"
                    }`}
                  >
                    {complaint.status === "Credited" && complaint.creditAmount !== null
                      ? t("Complaints.credited", {
                          amount: format.number(complaint.creditAmount, takaFormat(complaint.creditAmount)),
                        })
                      : t(`Complaints.status.${complaint.status}`)}
                  </span>
                </div>
                <p className="text-sm text-text-secondary">
                  {t(`Complaints.reasons.${complaint.reason}`)} ·{" "}
                  {format.dateTime(new Date(complaint.createdAt), dateTime)}
                </p>
                {complaint.resolutionNote && <p className="text-sm">“{complaint.resolutionNote}”</p>}
              </li>
            ))}
          </ul>
        )}
      </section>
    </div>
  );
}
