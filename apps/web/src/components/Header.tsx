import { useTranslations } from "next-intl";
import { getTranslations } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { REFRESH_TOKEN_COOKIE } from "@/auth/cookies";
import { Link } from "@/i18n/navigation";
import { LanguageSwitch } from "./LanguageSwitch";

/** The bar at the top of every page: logo, "This week", log in or account, language. */
export function Header() {
  const t = useTranslations("Header");

  return (
    <header className="sticky top-0 z-10 border-b border-stone-200 bg-white/90 backdrop-blur">
      <div className="mx-auto flex max-w-5xl items-center gap-2 px-4 py-3">
        <Link href="/" className="flex items-center gap-2">
          {/* Placeholder logo until the real one is designed: the first letter of ফসল on a green leaf shape. */}
          <span className="flex size-9 items-center justify-center rounded-tl-2xl rounded-br-2xl bg-brand-600 text-lg font-bold text-white">
            ফ
          </span>
          <span className="text-lg font-bold text-stone-900">{t("logo")}</span>
        </Link>

        <nav className="ml-auto flex items-center gap-1 sm:gap-2">
          <Link href="/" className="hidden rounded-full px-3 py-2 text-stone-600 hover:text-stone-900 sm:inline">
            {t("home")}
          </Link>
          {/* Reading the login cookie happens per request, so it streams in after the rest of the header. */}
          <Suspense fallback={<span className="inline-block w-20" />}>
            <AccountLink />
          </Suspense>
          <LanguageSwitch />
        </nav>
      </div>
    </header>
  );
}

/** "Log in" for visitors, "My account" for logged-in buyers. */
async function AccountLink() {
  const t = await getTranslations("Header");
  const cookieStore = await cookies();
  const isLoggedIn = cookieStore.has(REFRESH_TOKEN_COOKIE);

  return (
    <Link
      href={isLoggedIn ? "/account" : "/login"}
      className="rounded-full px-3 py-2 font-medium text-brand-700 hover:bg-brand-50"
    >
      {isLoggedIn ? t("account") : t("logIn")}
    </Link>
  );
}
