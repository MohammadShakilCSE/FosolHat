"use client";

import type { Schema } from "@fosolhat/api-client/fetch";
import { useFormatter, useLocale, useTranslations } from "next-intl";
import { useState, useTransition } from "react";
import { Link } from "@/i18n/navigation";
import { takaFormat } from "@/lib/money";
import {
  cancelFarmBox,
  pauseFarmBox,
  resumeFarmBox,
  subscribeToFarmBox,
  type FarmBoxSubscriptionResult,
} from "@/farm-boxes/actions";

type FarmBox = Schema<"PublicFarmBoxDto">;
type FarmBoxSubscription = Schema<"FarmBoxSubscriptionDto">;

/** Who is looking at the page, and their subscription if they are a buyer (null = no box yet). */
export type BuyerState =
  | { kind: "guest" }
  | { kind: "teamAccount" }
  | { kind: "noOrganization" }
  | { kind: "buyer"; subscription: FarmBoxSubscription | null };

interface FarmBoxPickerProps {
  boxes: FarmBox[];
  initialBuyer: BuyerState;
}

/** The buyer's subscription (with pause, resume and cancel) above the list of boxes to choose from. */
export function FarmBoxPicker({ boxes, initialBuyer }: FarmBoxPickerProps) {
  const t = useTranslations();
  const [buyer, setBuyer] = useState<BuyerState>(initialBuyer);
  const [errorCode, setErrorCode] = useState<string | null>(null);
  const [isSaving, startTransition] = useTransition();

  const subscription = buyer.kind === "buyer" ? buyer.subscription : null;

  function save(change: () => Promise<FarmBoxSubscriptionResult>) {
    startTransition(async () => {
      const result = await change();
      setErrorCode(result.errorCode);
      if (result.errorCode === null) {
        setBuyer({ kind: "buyer", subscription: result.subscription });
      }
    });
  }

  function cancel() {
    if (window.confirm(t("FarmBoxes.cancelConfirm"))) {
      save(cancelFarmBox);
    }
  }

  const errorMessage = errorCode === null ? null : t.has(`Errors.${errorCode}`) ? t(`Errors.${errorCode}`) : t("Errors.unknown");

  return (
    <div className="mt-8 space-y-6">
      {subscription !== null && (
        <MySubscription
          subscription={subscription}
          isSaving={isSaving}
          onPause={() => save(pauseFarmBox)}
          onResume={() => save(resumeFarmBox)}
          onCancel={cancel}
        />
      )}

      {buyer.kind === "teamAccount" && <Hint text={t("FarmBoxes.notABuyer")} />}
      {buyer.kind === "noOrganization" && (
        <Hint text={t("FarmBoxes.setUpFirst")} linkHref="/organization" linkText={t("FarmBoxes.setUpLink")} />
      )}

      {errorMessage && (
        <p role="alert" className="rounded-md bg-danger/10 p-3 text-sm text-danger">
          {errorMessage}
        </p>
      )}

      {boxes.length === 0 && <p className="text-lg text-text-secondary">{t("FarmBoxes.noBoxes")}</p>}

      <div className="grid gap-6 md:grid-cols-2">
        {boxes.map((box) => (
          <BoxCard
            key={box.id}
            box={box}
            buyer={buyer}
            isMine={subscription?.farmBoxId === box.id}
            isSaving={isSaving}
            onChoose={() => save(() => subscribeToFarmBox(box.id))}
          />
        ))}
      </div>
    </div>
  );
}

interface MySubscriptionProps {
  subscription: FarmBoxSubscription;
  isSaving: boolean;
  onPause: () => void;
  onResume: () => void;
  onCancel: () => void;
}

function MySubscription({ subscription, isSaving, onPause, onResume, onCancel }: MySubscriptionProps) {
  const t = useTranslations("FarmBoxes");
  const format = useFormatter();
  const locale = useLocale();

  return (
    <section className="space-y-4 rounded-lg border border-primary-light bg-surface p-6 shadow-sm">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="text-sm text-text-secondary">{t("yourBox")}</p>
          <h2 className="text-xl font-bold">
            {locale === "bn" ? subscription.farmBoxNameBn : subscription.farmBoxNameEn}
          </h2>
          <p className="text-sm text-text-secondary">
            {t("aboutPerWeek", { price: format.number(subscription.approxPrice, takaFormat(subscription.approxPrice)) })}
          </p>
        </div>
        <span
          className={
            subscription.isPaused
              ? "rounded-full bg-surface-secondary px-3 py-1 text-sm font-semibold text-text-secondary"
              : "rounded-full bg-primary-light px-3 py-1 text-sm font-semibold text-primary-dark"
          }
        >
          {subscription.isPaused ? t("paused") : t("active")}
        </span>
      </div>

      <p className="text-sm text-text-secondary">{subscription.isPaused ? t("pausedHelp") : t("activeHelp")}</p>

      <div className="flex flex-wrap gap-3">
        {subscription.isPaused ? (
          <button
            type="button"
            onClick={onResume}
            disabled={isSaving}
            className="rounded-md bg-primary px-5 py-2.5 font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover disabled:opacity-60"
          >
            {t("resume")}
          </button>
        ) : (
          <button
            type="button"
            onClick={onPause}
            disabled={isSaving}
            className="rounded-md border border-border bg-surface px-5 py-2.5 font-semibold text-text-primary transition-colors duration-200 hover:bg-surface-secondary disabled:opacity-60"
          >
            {t("pause")}
          </button>
        )}
        <button
          type="button"
          onClick={onCancel}
          disabled={isSaving}
          className="rounded-md border border-border bg-surface px-5 py-2.5 font-semibold text-text-primary transition-colors duration-200 hover:border-danger hover:text-danger disabled:opacity-60"
        >
          {t("cancel")}
        </button>
      </div>
    </section>
  );
}

interface BoxCardProps {
  box: FarmBox;
  buyer: BuyerState;
  /** True when this is the box the buyer gets now. */
  isMine: boolean;
  isSaving: boolean;
  onChoose: () => void;
}

function BoxCard({ box, buyer, isMine, isSaving, onChoose }: BoxCardProps) {
  const t = useTranslations();
  const format = useFormatter();
  const locale = useLocale();

  const description = locale === "bn" ? box.descriptionBn : box.descriptionEn;

  return (
    <article
      className={
        isMine
          ? "flex flex-col gap-4 rounded-lg border-2 border-primary bg-surface p-6 shadow-sm"
          : "flex flex-col gap-4 rounded-lg border border-border bg-surface p-6 shadow-sm"
      }
    >
      <div>
        <h2 className="text-xl font-bold">{locale === "bn" ? box.nameBn : box.nameEn}</h2>
        <p className="font-semibold text-primary-dark">
          {t("FarmBoxes.aboutPerWeek", { price: format.number(box.approxPrice, takaFormat(box.approxPrice)) })}
        </p>
        {description && <p className="mt-2 text-text-secondary">{description}</p>}
      </div>

      <div className="flex-1">
        <h3 className="text-sm font-semibold tracking-wide text-text-secondary uppercase">{t("FarmBoxes.thisWeek")}</h3>
        {box.thisWeek === null ? (
          <p className="mt-2 text-sm text-text-secondary">{t("FarmBoxes.notDecided")}</p>
        ) : (
          <ul className="mt-2 divide-y divide-border-light">
            {box.thisWeek.items.map((item) => (
              <li key={item.productId} className="flex justify-between gap-3 py-1.5">
                <span>{locale === "bn" ? item.productNameBn : item.productNameEn}</span>
                <span className="font-medium">
                  {format.number(item.quantity)} {t(`UnitShort.${item.unit}`)}
                </span>
              </li>
            ))}
          </ul>
        )}
      </div>

      <ChooseButton buyer={buyer} isMine={isMine} isSaving={isSaving} onChoose={onChoose} />
    </article>
  );
}

function ChooseButton({ buyer, isMine, isSaving, onChoose }: Omit<BoxCardProps, "box">) {
  const t = useTranslations("FarmBoxes");

  if (isMine) {
    return <p className="font-semibold text-primary">{t("yourBoxBadge")}</p>;
  }

  if (buyer.kind === "guest") {
    return (
      <Link
        href="/login"
        className="inline-block rounded-md bg-primary px-5 py-2.5 text-center font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover"
      >
        {t("logInToSubscribe")}
      </Link>
    );
  }

  if (buyer.kind !== "buyer") {
    return null;
  }

  return (
    <button
      type="button"
      onClick={onChoose}
      disabled={isSaving}
      className="rounded-md bg-primary px-5 py-2.5 font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover disabled:opacity-60"
    >
      {buyer.subscription === null ? t("subscribe") : t("switchToThis")}
    </button>
  );
}

function Hint({ text, linkHref, linkText }: { text: string; linkHref?: "/organization"; linkText?: string }) {
  return (
    <div className="space-y-2 rounded-lg border border-primary-light bg-primary-light p-5 text-primary-dark">
      <p>{text}</p>
      {linkHref && (
        <Link href={linkHref} className="inline-block font-semibold underline">
          {linkText}
        </Link>
      )}
    </div>
  );
}
