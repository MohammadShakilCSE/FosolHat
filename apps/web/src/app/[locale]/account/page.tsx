import { getFormatter, getTranslations, setRequestLocale } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { logOut } from "@/auth/actions";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { Link, redirect } from "@/i18n/navigation";
import { apiClient, bearer } from "@/lib/api";
import { takaFormat } from "@/lib/money";
import { loadMyOrganization } from "@/organizations/load";
import { ChangePasswordForm } from "./ChangePasswordForm";

export default async function AccountPage({ params }: PageProps<"/[locale]/account">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("Account");

  return (
    <Container className="py-10 sm:py-14">
      <div className="mx-auto max-w-lg space-y-6">
        <h1 className="text-2xl font-bold">{t("title")}</h1>
        {/* Who is logged in is known only per request (cookie), so this part streams in. */}
        <Suspense fallback={<div className="h-48 animate-pulse rounded-lg bg-surface-secondary" />}>
          <AccountDetails locale={locale} />
        </Suspense>
      </div>
    </Container>
  );
}

async function AccountDetails({ locale }: { locale: string }) {
  const t = await getTranslations("Account");
  const format = await getFormatter();

  // proxy.ts has already renewed an expired access token, so no access cookie means "not logged in".
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return redirect({ href: "/login", locale });
  }

  const { data: user } = await apiClient.GET("/auth/me", { headers: bearer(accessToken) });
  if (user === undefined) {
    // The token was rejected (user deactivated, logged out elsewhere): log in again.
    return redirect({ href: "/login", locale });
  }

  const dateFormat = { day: "numeric", month: "long", year: "numeric" } as const;

  return (
    <div className="space-y-6">
      <dl className="divide-y divide-border-light rounded-lg border border-border bg-surface px-6 py-2 shadow-sm">
        <Row label={t("phone")} value={user.phoneNumber} />
        <Row label={t("memberSince")} value={format.dateTime(new Date(user.createdAt), dateFormat)} />
        {user.lastLoginAt && (
          <Row
            label={t("lastLogin")}
            value={format.dateTime(new Date(user.lastLoginAt), { ...dateFormat, hour: "numeric", minute: "2-digit" })}
          />
        )}
      </dl>

      <MyOrganizationLink accessToken={accessToken} />
      <MyWalletLink accessToken={accessToken} />
      <MyComplaintsLink accessToken={accessToken} />
      <MyOrders accessToken={accessToken} />
      <ChangePasswordForm />

      {/* A form calling a server action: works even before the page's JavaScript has loaded. */}
      <form action={logOut.bind(null, locale)}>
        <button
          type="submit"
          className="w-full rounded-md border border-border bg-surface px-4 py-3 font-semibold text-text-primary transition-colors duration-200 hover:border-secondary-dark hover:bg-surface-secondary"
        >
          {t("logOut")}
        </button>
      </form>
    </div>
  );
}

/** The buyer's business or household and standing order, with links to manage them, or a button to set one up. Nothing for team accounts. */
async function MyOrganizationLink({ accessToken }: { accessToken: string }) {
  const t = await getTranslations("Organization");
  const tStanding = await getTranslations("StandingOrder");
  const tFarmBoxes = await getTranslations("FarmBoxes");
  const myOrganization = await loadMyOrganization(accessToken);

  if (myOrganization.kind === "found") {
    return (
      <>
        <Link
          href="/organization"
          className="flex items-center justify-between gap-4 rounded-lg border border-border bg-surface p-5 shadow-sm transition-colors duration-200 hover:bg-surface-secondary"
        >
          <span>
            <span className="block text-sm text-text-secondary">{t("title")}</span>
            <span className="block text-lg font-bold">{myOrganization.organization.name}</span>
          </span>
          <span className="text-sm font-semibold text-primary">{t("manage")}</span>
        </Link>
        <Link
          href="/standing-order"
          className="flex items-center justify-between gap-4 rounded-lg border border-border bg-surface p-5 shadow-sm transition-colors duration-200 hover:bg-surface-secondary"
        >
          <span>
            <span className="block text-lg font-bold">{tStanding("title")}</span>
            <span className="block text-sm text-text-secondary">{tStanding("accountHint")}</span>
          </span>
          <span className="text-sm font-semibold text-primary">{t("manage")}</span>
        </Link>
        <Link
          href="/farm-boxes"
          className="flex items-center justify-between gap-4 rounded-lg border border-border bg-surface p-5 shadow-sm transition-colors duration-200 hover:bg-surface-secondary"
        >
          <span>
            <span className="block text-lg font-bold">{tFarmBoxes("title")}</span>
            <span className="block text-sm text-text-secondary">{tFarmBoxes("accountHint")}</span>
          </span>
          <span className="text-sm font-semibold text-primary">{t("manage")}</span>
        </Link>
      </>
    );
  }

  if (myOrganization.kind === "none") {
    return (
      <div className="space-y-3 rounded-lg border border-primary-light bg-primary-light p-5 text-primary-dark">
        <p>{t("setUpIntro")}</p>
        <Link href="/organization" className="inline-block font-semibold underline">
          {t("setUpLink")}
        </Link>
      </div>
    );
  }

  return null;
}

/** The buyer's wallet balance, linking to the full history. Nothing when there is no wallet (team account, no business yet). */
async function MyWalletLink({ accessToken }: { accessToken: string }) {
  const t = await getTranslations("Account");
  const format = await getFormatter();

  const { data: wallet } = await apiClient.GET("/wallet", { headers: bearer(accessToken) });
  if (wallet === undefined) {
    return null;
  }

  return (
    <Link
      href="/wallet"
      className="flex items-center justify-between gap-4 rounded-lg border border-border bg-surface p-5 shadow-sm transition-colors duration-200 hover:bg-surface-secondary"
    >
      <span>
        <span className="block text-lg font-bold">{t("wallet")}</span>
        <span className="block text-sm text-text-secondary">{t("walletHint")}</span>
      </span>
      <span className="text-right">
        <span className={`block text-lg font-bold ${wallet.balance < 0 ? "text-danger" : "text-primary-dark"}`}>
          {format.number(wallet.balance, takaFormat(wallet.balance))}
        </span>
        <span className="block text-sm font-semibold text-primary">{t("view")}</span>
      </span>
    </Link>
  );
}

/** A link to report a problem with a delivery. Only for buyers with a business or household (the wallet exists). */
async function MyComplaintsLink({ accessToken }: { accessToken: string }) {
  const t = await getTranslations("Account");

  const { data: deliveries } = await apiClient.GET("/complaints/deliveries", { headers: bearer(accessToken) });
  if (deliveries === undefined) {
    return null;
  }

  return (
    <Link
      href="/complaints"
      className="flex items-center justify-between gap-4 rounded-lg border border-border bg-surface p-5 shadow-sm transition-colors duration-200 hover:bg-surface-secondary"
    >
      <span>
        <span className="block text-lg font-bold">{t("complaints")}</span>
        <span className="block text-sm text-text-secondary">{t("complaintsHint")}</span>
      </span>
      <span className="text-sm font-semibold text-primary">{t("view")}</span>
    </Link>
  );
}

/** The buyer's latest orders, and a button to this week's order page. Team accounts (Ops, Admin) can't order: nothing shown. */
async function MyOrders({ accessToken }: { accessToken: string }) {
  const t = await getTranslations("Order");
  const tDetails = await getTranslations("OrderDetails");
  const format = await getFormatter();

  const { data: orders } = await apiClient.GET("/orders", { headers: bearer(accessToken) });
  if (orders === undefined) {
    return null;
  }

  return (
    <section className="space-y-3 rounded-lg border border-border bg-surface p-6 shadow-sm">
      <h2 className="text-lg font-bold">{t("myOrders")}</h2>

      {orders.length === 0 ? (
        <p className="text-text-secondary">{t("noOrders")}</p>
      ) : (
        <ul className="divide-y divide-border-light">
          {orders.slice(0, 5).map((order) => (
            <li key={order.id}>
              <Link
                href={{ pathname: "/orders", query: { id: order.id } }}
                className="flex items-center justify-between gap-4 py-2.5 transition-colors duration-200 hover:text-primary"
              >
                <div>
                  <p className="font-medium">
                    {t("orderFor", { cutoff: format.dateTime(new Date(order.cutoffAt), { day: "numeric", month: "long" }) })}
                  </p>
                  {/* Once there is a delivery, where it is says more than "Final". */}
                  <p className="text-sm text-text-secondary">
                    {order.delivery ? tDetails(`progress.${order.delivery.progress}`) : t(`status.${order.status}`)}
                  </p>
                </div>
                <span className="font-semibold">
                  {format.number(order.delivery?.deliveredTotal ?? order.total, takaFormat(order.delivery?.deliveredTotal ?? order.total))}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}

      <Link
        href="/order"
        className="block w-full rounded-md bg-primary px-4 py-3 text-center font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover"
      >
        {t("orderThisWeek")}
      </Link>
    </section>
  );
}

function Row({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex justify-between gap-4 py-3">
      <dt className="text-text-secondary">{label}</dt>
      <dd className="text-right font-medium">{value}</dd>
    </div>
  );
}
