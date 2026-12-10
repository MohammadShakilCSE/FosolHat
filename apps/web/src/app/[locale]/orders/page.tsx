import type { Schema } from "@fosolhat/api-client/fetch";
import { getFormatter, getLocale, getTranslations, setRequestLocale } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { Notice } from "@/components/Notice";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { Link, redirect } from "@/i18n/navigation";
import { apiClient, bearer } from "@/lib/api";
import { takaFormat } from "@/lib/money";

type Order = Schema<"OrderDto">;

/** One order: its products, and where the delivery is (packing, on the way, delivered) with what was accepted. */
// The order id is in the query (/orders?id=...) rather than the path, so the page shell
// (header, footer) is the same for every order and can be prepared at build time.
export default async function OrderPage({ params, searchParams }: PageProps<"/[locale]/orders">) {
  const { locale } = await params;
  setRequestLocale(locale);

  return (
    <Container className="py-10 sm:py-14">
      <div className="mx-auto max-w-2xl">
        {/* Who is logged in is known only per request (cookie), so the page streams in. */}
        <Suspense fallback={<div className="h-96 animate-pulse rounded-lg bg-surface-secondary" />}>
          <OrderDetails locale={locale} searchParams={searchParams} />
        </Suspense>
      </div>
    </Container>
  );
}

async function OrderDetails({
  locale,
  searchParams,
}: {
  locale: string;
  searchParams: Promise<Record<string, string | string[] | undefined>>;
}) {
  const { id } = await searchParams;
  const orderId = typeof id === "string" ? id : "";
  const t = await getTranslations();
  const format = await getFormatter();
  const language = await getLocale();

  // proxy.ts has already renewed an expired access token, so no access cookie means "not logged in".
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return redirect({ href: "/login", locale });
  }

  if (orderId === "") {
    return <Notice text={t("OrderDetails.notFound")} />;
  }

  const { data: order, response } = await apiClient.GET("/orders/{orderId}", {
    params: { path: { orderId } },
    headers: bearer(accessToken),
  });
  if (response.status === 401) {
    return redirect({ href: "/login", locale });
  }
  if (order === undefined) {
    // 403 (another buyer's order) and 404 look the same to the buyer: there is no such order for them.
    return <Notice text={t("OrderDetails.notFound")} />;
  }

  const delivery = order.delivery;
  const date = { day: "numeric", month: "long" } as const;
  const dateTime = { day: "numeric", month: "short", hour: "numeric", minute: "2-digit" } as const;
  const taka = (value: number) => format.number(value, takaFormat(value));

  const canComplain = delivery?.deliveredAt != null && isWithinComplaintWindow(delivery.deliveredAt);

  // On hold: say how much is still missing from the wallet (the wallet is read only for held orders).
  let amountToAdd = 0;
  if (order.status === "OnHold") {
    const { data: wallet } = await apiClient.GET("/wallet", { headers: bearer(accessToken) });
    amountToAdd = Math.max(0, order.total - (wallet?.balance ?? 0));
  }

  return (
    <div className="space-y-6">
      <div>
        <Link href="/account" className="text-sm font-semibold text-primary">
          ← {t("OrderDetails.back")}
        </Link>
        <h1 className="mt-2 font-display text-4xl leading-tight font-bold text-primary-dark">
          {t("OrderDetails.title", { cutoff: format.dateTime(new Date(order.cutoffAt), date) })}
        </h1>
        <p className="mt-2 text-lg text-text-secondary">{statusLine(order, t)}</p>
      </div>

      {order.status === "OnHold" && order.holdUntil && (
        <section className="rounded-lg border border-danger/30 bg-danger/10 p-6">
          <h2 className="text-lg font-bold text-danger">{t("OrderDetails.onHoldTitle")}</h2>
          <p className="mt-2">
            {t("OrderDetails.onHoldText", {
              amount: taka(amountToAdd),
              until: format.dateTime(new Date(order.holdUntil), dateTime),
            })}
          </p>
          <Link
            href="/wallet"
            className="mt-4 inline-block rounded-md bg-primary px-6 py-3 font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover"
          >
            {t("OrderDetails.addMoney")}
          </Link>
        </section>
      )}

      {order.status === "Locked" && (
        <section className="rounded-lg border border-border bg-surface p-6 shadow-sm">
          <h2 className="text-lg font-bold">{t("OrderDetails.deliveryTitle")}</h2>
          <ol className="mt-4 space-y-3">
            <Step done label={t("OrderDetails.steps.ordered")} when={format.dateTime(new Date(order.lockedAt ?? order.cutoffAt), dateTime)} />
            <Step
              done={delivery?.packedAt != null}
              label={t("OrderDetails.steps.packed")}
              when={delivery?.packedAt ? format.dateTime(new Date(delivery.packedAt), dateTime) : null}
            />
            <Step
              done={delivery?.pickedUpAt != null}
              label={t("OrderDetails.steps.onTheWay")}
              when={delivery?.pickedUpAt ? format.dateTime(new Date(delivery.pickedUpAt), dateTime) : null}
            />
            <Step
              done={delivery?.deliveredAt != null}
              label={t("OrderDetails.steps.delivered")}
              when={delivery?.deliveredAt ? format.dateTime(new Date(delivery.deliveredAt), dateTime) : null}
            />
          </ol>
          {delivery?.driverPhoneNumber && (
            <p className="mt-4 rounded-md bg-primary-light p-3 text-primary-dark">
              {t("OrderDetails.driver")}{" "}
              <a href={`tel:${delivery.driverPhoneNumber}`} className="font-semibold underline">
                {delivery.driverPhoneNumber.replace(/^\+88/, "")}
              </a>
            </p>
          )}
          {delivery?.receiverName && (
            <p className="mt-4 text-text-secondary">{t("OrderDetails.receivedBy", { name: delivery.receiverName })}</p>
          )}
        </section>
      )}

      <section className="rounded-lg border border-border bg-surface p-6 shadow-sm">
        <h2 className="text-lg font-bold">{t("OrderDetails.products")}</h2>
        <ul className="mt-3 divide-y divide-border-light">
          {order.lines.map((line) => {
            const accepted = delivery?.acceptedLines.find((l) => l.productId === line.productId);
            const refused = accepted !== undefined && accepted.acceptedQuantity < line.quantity;
            return (
              <li key={line.productId} className="flex items-start justify-between gap-4 py-3">
                <div>
                  <p className="font-medium">{language === "bn" ? line.productNameBn : line.productNameEn}</p>
                  <p className="text-sm text-text-secondary">
                    {format.number(line.quantity)} {t(`UnitShort.${line.unit}`)} × {taka(line.unitPrice)}
                  </p>
                  {refused && (
                    <p className="text-sm text-accent-dark">
                      {t("OrderDetails.accepted", {
                        quantity: format.number(accepted.acceptedQuantity),
                        unit: t(`UnitShort.${line.unit}`),
                      })}
                    </p>
                  )}
                </div>
                <span className="font-semibold whitespace-nowrap">
                  {accepted === undefined ? taka(line.lineTotal) : taka(Math.round(accepted.acceptedQuantity * line.unitPrice * 100) / 100)}
                </span>
              </li>
            );
          })}
        </ul>
        <div className="mt-3 flex items-center justify-between border-t border-border pt-3">
          <span className="font-bold">{delivery?.deliveredTotal != null ? t("OrderDetails.youPay") : t("Order.total")}</span>
          <span className="text-right">
            <span className="block text-xl font-bold">{taka(delivery?.deliveredTotal ?? order.total)}</span>
            {delivery?.deliveredTotal != null && delivery.deliveredTotal !== order.total && (
              <span className="block text-sm text-text-secondary line-through">{taka(order.total)}</span>
            )}
          </span>
        </div>
      </section>

      {canComplain && (
        <Link
          href="/complaints"
          className="block rounded-md border border-border bg-surface px-4 py-3 text-center font-semibold text-primary transition-colors duration-200 hover:bg-surface-secondary"
        >
          {t("OrderDetails.reportProblem")}
        </Link>
      )}
    </div>
  );
}

/** One line of "where is my order": a filled dot when done, with the time. */
function Step({ done, label, when }: { done: boolean; label: string; when: string | null }) {
  return (
    <li className="flex items-center gap-3">
      <span
        aria-hidden
        className={`h-3.5 w-3.5 shrink-0 rounded-full border-2 ${done ? "border-primary bg-primary" : "border-border bg-surface"}`}
      />
      <span className={done ? "font-medium" : "text-text-muted"}>{label}</span>
      {when && <span className="ml-auto text-sm text-text-secondary">{when}</span>}
    </li>
  );
}

/** Complaints are possible for 24 hours after delivery (the API checks this too). */
function isWithinComplaintWindow(deliveredAt: string): boolean {
  const dayInMilliseconds = 24 * 60 * 60 * 1000;
  return Date.now() - new Date(deliveredAt).getTime() < dayInMilliseconds;
}

/** One sentence about the order as a whole, e.g. "On the way" or "Open for changes". */
function statusLine(order: Order, t: (key: string) => string): string {
  if (order.delivery) {
    return t(`OrderDetails.progress.${order.delivery.progress}`);
  }
  if (order.status === "Locked") {
    return t("OrderDetails.waitingForPacking");
  }
  return t(`Order.status.${order.status}`);
}
