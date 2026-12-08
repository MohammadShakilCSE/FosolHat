import { getFormatter, getTranslations, setRequestLocale } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { logOut } from "@/auth/actions";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { redirect } from "@/i18n/navigation";
import { apiClient, bearer } from "@/lib/api";

export default async function AccountPage({ params }: PageProps<"/[locale]/account">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("Account");

  return (
    <div className="mx-auto max-w-lg space-y-6">
      <h1 className="text-2xl font-bold">{t("title")}</h1>
      {/* Who is logged in is known only per request (cookie), so this part streams in. */}
      <Suspense fallback={<div className="h-48 animate-pulse rounded-2xl bg-stone-50" />}>
        <AccountDetails locale={locale} />
      </Suspense>
    </div>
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
      <dl className="divide-y divide-stone-100 rounded-2xl border border-stone-200 px-6 py-2">
        <Row label={t("phone")} value={user.phoneNumber} />
        <Row label={t("memberSince")} value={format.dateTime(new Date(user.createdAt), dateFormat)} />
        {user.lastLoginAt && (
          <Row
            label={t("lastLogin")}
            value={format.dateTime(new Date(user.lastLoginAt), { ...dateFormat, hour: "numeric", minute: "2-digit" })}
          />
        )}
      </dl>

      <p className="rounded-2xl bg-brand-50 p-5 text-brand-800">{t("ordersSoon")}</p>

      {/* A form calling a server action: works even before the page's JavaScript has loaded. */}
      <form action={logOut.bind(null, locale)}>
        <button
          type="submit"
          className="w-full rounded-xl border border-stone-300 px-4 py-3 font-semibold text-stone-700 hover:bg-stone-50"
        >
          {t("logOut")}
        </button>
      </form>
    </div>
  );
}

function Row({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex justify-between gap-4 py-3">
      <dt className="text-stone-500">{label}</dt>
      <dd className="text-right font-medium">{value}</dd>
    </div>
  );
}
