"use client";

import type { Schema } from "@fosolhat/api-client/fetch";
import { useFormatter, useLocale, useTranslations } from "next-intl";
import { useState, useTransition } from "react";
import { Link } from "@/i18n/navigation";
import { cancelOrder, changeDeliverySlot, setOrderLine, type OrderResult } from "@/orders/actions";
import { saveStandingOrderFromOrder } from "@/standing-orders/actions";
import { takaFormat } from "@/lib/money";
import { QuantityControl } from "./QuantityControl";

type Order = Schema<"OrderDto">;
type CatalogCategory = Schema<"CatalogCategoryDto">;
type DeliverySlot = Schema<"DeliverySlot">;

// In delivery-day order. Must match the backend (Domain/Common/DeliverySlot.cs).
const deliverySlots: DeliverySlot[] = ["Morning", "Afternoon"];

interface OrderFormProps {
  /** Whose order it is: every member of the organization sees and changes the same order. */
  organizationName: string;
  cycleId: string;
  /** The last moment the order can change (UTC). */
  cutoffAt: string;
  /** This week's products with their prices. */
  categories: CatalogCategory[];
  /** The buyer's order for this cycle, or null if they haven't ordered anything yet. */
  initialOrder: Order | null;
}

/**
 * This week's products, each with a quantity control, and the order summary next to them (below on phones).
 * Every change is saved straight away; the page then shows the order as the API returned it.
 */
export function OrderForm({ organizationName, cycleId, cutoffAt, categories, initialOrder }: OrderFormProps) {
  const t = useTranslations();
  const format = useFormatter();
  const locale = useLocale();

  const [order, setOrder] = useState<Order | null>(initialOrder);
  const [errorCode, setErrorCode] = useState<string | null>(null);
  // True after "Repeat every week" worked, to show where to manage the standing order.
  const [savedAsStandingOrder, setSavedAsStandingOrder] = useState(false);
  // One change at a time: the controls are disabled while a change is being saved.
  const [isSaving, startTransition] = useTransition();

  const isLocked = order?.status === "Locked";
  // On hold: past the cut-off, waiting for money in the wallet. Like a locked order, nothing can change.
  const isOnHold = order?.status === "OnHold";
  const isFinal = isLocked || isOnHold;
  const isCancelled = order?.status === "Cancelled";

  function quantityOf(productId: string): number {
    // A cancelled order keeps its lines, but nothing is ordered: show 0 everywhere.
    if (order === null || isCancelled) {
      return 0;
    }
    const line = order.lines.find((l) => l.productId === productId);
    return line?.quantity ?? 0;
  }

  function save(change: () => Promise<OrderResult>) {
    startTransition(async () => {
      const result = await change();
      setErrorCode(result.errorCode);
      if (result.order !== null) {
        setOrder(result.order);
      }
    });
  }

  function changeQuantity(productId: string, quantity: number) {
    save(() => setOrderLine(cycleId, productId, quantity));
  }

  function repeatEveryWeek() {
    if (order === null) {
      return;
    }
    const orderId = order.id;
    startTransition(async () => {
      const result = await saveStandingOrderFromOrder(orderId);
      setErrorCode(result.errorCode);
      setSavedAsStandingOrder(result.errorCode === null);
    });
  }

  function chooseSlot(deliverySlot: DeliverySlot) {
    if (order !== null && order.deliverySlot !== deliverySlot) {
      const orderId = order.id;
      save(() => changeDeliverySlot(orderId, deliverySlot));
    }
  }

  function cancel() {
    if (order !== null && window.confirm(t("Order.cancelConfirm"))) {
      save(() => cancelOrder(order.id));
    }
  }

  // The API's error codes ("order.cutoff_passed") are keys in messages/*.json under "Errors".
  const errorMessage = errorCode === null ? null : t.has(`Errors.${errorCode}`) ? t(`Errors.${errorCode}`) : t("Errors.unknown");
  const cutoffText = format.dateTime(new Date(cutoffAt), { weekday: "long", day: "numeric", month: "long", hour: "numeric", minute: "2-digit" });
  const orderedLines = order !== null && !isCancelled ? order.lines : [];
  const total = order !== null && !isCancelled ? order.total : 0;

  return (
    <div className="grid gap-8 lg:grid-cols-[1fr_22rem]">
      <div className="space-y-10">
        {categories.map((category) => (
          <section key={category.id}>
            <h2 className="mb-4 font-display text-2xl font-bold text-primary-dark">
              {locale === "bn" ? category.nameBn : category.nameEn}
            </h2>
            <ul className="divide-y divide-border-light rounded-lg border border-border bg-surface shadow-sm">
              {category.products.map((product) => (
                <li key={product.id} className="flex flex-wrap items-center justify-between gap-3 px-4 py-3">
                  <div className="min-w-0">
                    <p className="font-semibold text-text-primary">{locale === "bn" ? product.nameBn : product.nameEn}</p>
                    {product.buyerPrice !== null && product.buyerPrice !== undefined && (
                      <p className="text-sm text-text-secondary">
                        {format.number(product.buyerPrice, takaFormat(product.buyerPrice))} {t(`PerUnit.${product.unit}`)}
                      </p>
                    )}
                  </div>
                  <QuantityControl
                    quantity={quantityOf(product.id)}
                    unit={product.unit}
                    disabled={isSaving || isFinal}
                    onChange={(quantity) => changeQuantity(product.id, quantity)}
                  />
                </li>
              ))}
            </ul>
          </section>
        ))}
      </div>

      {/* The summary stays in view while scrolling through the products on wide screens. */}
      <aside className="h-fit space-y-4 rounded-lg border border-border bg-surface p-5 shadow-sm lg:sticky lg:top-24">
        <div>
          <h2 className="text-xl font-bold">{t("Order.summaryTitle")}</h2>
          <p className="text-sm text-text-secondary">{t("Order.orderingFor", { name: organizationName })}</p>
        </div>

        {order !== null && order.fromStandingOrder && order.status === "Draft" && (
          <p className="rounded-md bg-secondary-light p-3 text-sm text-text-primary">{t("Order.fromStandingOrder")}</p>
        )}
        {order !== null && order.fromFarmBox && order.status === "Draft" && (
          <p className="rounded-md bg-secondary-light p-3 text-sm text-text-primary">{t("Order.fromFarmBox")}</p>
        )}
        {isLocked && <p className="rounded-md bg-primary-light p-3 text-sm text-primary-dark">{t("Order.locked")}</p>}
        {isOnHold && order.holdUntil && (
          <p className="rounded-md bg-danger/10 p-3 text-sm text-danger">
            {t("Order.onHold", {
              until: format.dateTime(new Date(order.holdUntil), { weekday: "long", hour: "numeric", minute: "2-digit" }),
            })}{" "}
            <Link href="/wallet" className="font-semibold underline">
              {t("Order.addMoney")}
            </Link>
          </p>
        )}
        {isCancelled && <p className="rounded-md bg-surface-secondary p-3 text-sm text-text-secondary">{t("Order.cancelled")}</p>}
        {errorMessage && (
          <p role="alert" className="rounded-md bg-danger/10 p-3 text-sm text-danger">
            {errorMessage}
          </p>
        )}

        {orderedLines.length === 0 ? (
          <p className="text-text-secondary">{t("Order.empty")}</p>
        ) : (
          <ul className="space-y-2">
            {orderedLines.map((line) => (
              <li key={line.productId} className="flex justify-between gap-3 text-sm">
                <span>
                  {locale === "bn" ? line.productNameBn : line.productNameEn}{" "}
                  <span className="text-text-secondary">
                    × {format.number(line.quantity)} {t(`UnitShort.${line.unit}`)}
                  </span>
                </span>
                <span className="font-medium">{format.number(line.lineTotal, takaFormat(line.lineTotal))}</span>
              </li>
            ))}
          </ul>
        )}

        <div className="flex items-baseline justify-between border-t border-border pt-3">
          <span className="font-semibold">{t("Order.total")}</span>
          <span className="font-display text-2xl font-bold text-primary-dark">
            {format.number(total, takaFormat(total))}
          </span>
        </div>

        {/* When on delivery day: starts as the organization's default (households afternoon, businesses morning). */}
        {order !== null && !isCancelled && order.lines.length > 0 && (
          <fieldset className="space-y-2">
            <legend className="mb-1 font-semibold">{t("Order.deliverySlot.title")}</legend>
            {deliverySlots.map((slot) => (
              <label
                key={slot}
                className="flex cursor-pointer items-center gap-3 rounded-md border border-border px-3 py-2 text-sm has-[:checked]:border-primary has-[:checked]:bg-primary-light has-[:disabled]:cursor-default"
              >
                <input
                  type="radio"
                  name="deliverySlot"
                  value={slot}
                  checked={order.deliverySlot === slot}
                  disabled={isSaving || isFinal}
                  onChange={() => chooseSlot(slot)}
                  className="accent-primary"
                />
                <span>
                  <span className="font-medium">{t(`Order.deliverySlot.${slot}`)}</span>{" "}
                  <span className="text-text-secondary">{t(`Order.deliverySlot.${slot}Time`)}</span>
                </span>
              </label>
            ))}
          </fieldset>
        )}

        <p className="text-sm text-text-secondary">{t("Order.payOnDelivery")}</p>
        {!isFinal && <p className="text-sm text-text-secondary">{t("Order.changeUntil", { cutoff: cutoffText })}</p>}

        {order !== null && !isCancelled && order.lines.length > 0 && (
          <button
            type="button"
            onClick={repeatEveryWeek}
            disabled={isSaving}
            className="w-full rounded-md border border-primary bg-surface px-4 py-2.5 font-semibold text-primary transition-colors duration-200 hover:bg-primary-light disabled:opacity-60"
          >
            {t("Order.repeatEveryWeek")}
          </button>
        )}
        {savedAsStandingOrder && (
          <p className="rounded-md bg-primary-light p-3 text-sm text-primary-dark">
            {t("Order.savedAsStandingOrder")}{" "}
            <Link href="/standing-order" className="font-semibold underline">
              {t("Order.manageStandingOrder")}
            </Link>
          </p>
        )}

        {order !== null && order.status === "Draft" && order.lines.length > 0 && (
          <button
            type="button"
            onClick={cancel}
            disabled={isSaving}
            className="w-full rounded-md border border-border bg-surface px-4 py-2.5 font-semibold text-text-primary transition-colors duration-200 hover:border-danger hover:text-danger disabled:opacity-60"
          >
            {t("Order.cancel")}
          </button>
        )}
      </aside>
    </div>
  );
}
