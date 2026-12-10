import type { Schema } from "@fosolhat/api-client/fetch";
import { getTranslations, setRequestLocale } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { Notice } from "@/components/Notice";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { apiClient, bearer } from "@/lib/api";
import { FarmBoxPicker, type BuyerState } from "./FarmBoxPicker";

type FarmBoxSubscription = Schema<"FarmBoxSubscriptionDto">;

/** The farm boxes on offer, with this week's contents, and the buyer's own subscription. Anyone may look. */
export default async function FarmBoxesPage({ params }: PageProps<"/[locale]/farm-boxes">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("FarmBoxes");

  return (
    <Container className="py-10 sm:py-14">
      <div className="mx-auto max-w-4xl">
        <h1 className="font-display text-4xl leading-tight font-bold text-primary-dark">{t("title")}</h1>
        <p className="mt-3 text-lg text-text-secondary">{t("intro")}</p>
        {/* Who is logged in is known only per request (cookie), so this part streams in. */}
        <Suspense fallback={<div className="mt-8 h-64 animate-pulse rounded-lg bg-surface-secondary" />}>
          <BoxesAndSubscription />
        </Suspense>
      </div>
    </Container>
  );
}

async function BoxesAndSubscription() {
  const t = await getTranslations("FarmBoxes");

  let boxes: Schema<"PublicFarmBoxDto">[] | undefined;
  try {
    const { data } = await apiClient.GET("/farm-boxes");
    boxes = data;
  } catch {
    boxes = undefined;
  }
  if (boxes === undefined) {
    return <Notice text={t("loadError")} />;
  }

  // proxy.ts has already renewed an expired access token, so no access cookie means "not logged in".
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  const buyer = accessToken === undefined ? ({ kind: "guest" } as const) : await loadBuyerState(accessToken);

  return <FarmBoxPicker boxes={boxes} initialBuyer={buyer} />;
}

/** What the logged-in person can do here: subscribe, nothing (team account), or set up their business first. */
async function loadBuyerState(accessToken: string): Promise<BuyerState> {
  try {
    const { data, response } = await apiClient.GET("/farm-box-subscription", { headers: bearer(accessToken) });

    if (response.status === 401) {
      return { kind: "guest" };
    }
    if (response.status === 403) {
      return { kind: "teamAccount" };
    }
    // 409 = no business or household set up yet.
    if (response.status === 409) {
      return { kind: "noOrganization" };
    }
    // 404 = a buyer who doesn't get a box (yet).
    const subscription: FarmBoxSubscription | null = response.status === 404 ? null : (data ?? null);
    return { kind: "buyer", subscription };
  } catch {
    return { kind: "guest" };
  }
}
