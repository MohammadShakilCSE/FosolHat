import { useTranslations } from "next-intl";
import { getTranslations } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { REFRESH_TOKEN_COOKIE } from "@/auth/cookies";
import { Link } from "@/i18n/navigation";
import { LanguageSwitch } from "./LanguageSwitch";
import { NavLink } from "./NavLink";

/** The bar at the top of every page: logo, "This week", log in or account, language. */
export function Header() {
  const t = useTranslations("Header");

  return (
    <header className="sticky top-0 z-10 bg-primary-dark shadow-md">
      <div className="mx-auto flex max-w-5xl items-center gap-2 px-4 py-3">
        <Link href="/" className="group flex items-center gap-2">
          {/* Placeholder logo until the real one is designed: the first letter of ফসল on a leaf shape. */}
          <span className="flex size-9 items-center justify-center rounded-tl-lg rounded-br-lg bg-accent text-lg font-bold text-text-primary transition-transform duration-200 group-hover:scale-105">
            ফ
          </span>
          <span className="text-lg font-bold text-surface">{t("logo")}</span>
        </Link>

        <nav className="ml-auto flex items-center gap-1 sm:gap-3">
          <span className="hidden sm:inline">
            <NavLink href="/">{t("home")}</NavLink>
          </span>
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

  return isLoggedIn ? <NavLink href="/account">{t("account")}</NavLink> : <NavLink href="/login">{t("logIn")}</NavLink>;
}
