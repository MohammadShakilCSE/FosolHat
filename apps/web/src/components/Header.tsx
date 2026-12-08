import { useTranslations } from "next-intl";
import { getTranslations } from "next-intl/server";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { REFRESH_TOKEN_COOKIE } from "@/auth/cookies";
import { Link } from "@/i18n/navigation";
import { LanguageSwitch } from "./LanguageSwitch";
import { MobileMenu } from "./MobileMenu";
import { NavLink } from "./NavLink";

/**
 * The header: a floating white card that stays at the top while you scroll.
 * Left: logo. Middle (laptop and wider): links to the parts of the home page. Right: language and the login button.
 * On phones the links and the button move into the ☰ menu.
 */
export function Header() {
  const t = useTranslations("Header");

  const links = [
    { href: "/#purpose", label: t("purpose") },
    { href: "/#how-it-works", label: t("howItWorks") },
    { href: "/#this-week", label: t("thisWeek") },
    { href: "/#produce", label: t("produce") },
  ];

  return (
    <header className="sticky top-0 z-20 px-4 pt-3">
      <div className="relative mx-auto flex max-w-6xl items-center gap-3 rounded-lg border border-border bg-surface/95 px-4 py-2.5 shadow-md backdrop-blur">
        <Link href="/" className="group flex items-center gap-2.5">
          {/* Placeholder logo until the real one is designed: the first letter of ফসল. */}
          <span className="flex size-9 items-center justify-center rounded-sm bg-primary-dark text-lg font-bold text-accent-light transition-transform duration-200 group-hover:scale-105">
            ফ
          </span>
          <span className="text-lg font-bold text-primary-dark">{t("logo")}</span>
        </Link>

        <nav className="mx-auto hidden items-center gap-6 lg:flex">
          {links.map((link) => (
            <NavLink key={link.href} href={link.href}>
              {link.label}
            </NavLink>
          ))}
        </nav>

        <div className="ml-auto flex items-center gap-2 lg:ml-0">
          <LanguageSwitch />
          <span className="hidden lg:inline">
            {/* Reading the login cookie happens per request, so the button streams in after the rest. */}
            <Suspense fallback={<span className="inline-block w-24" />}>
              <AccountButton />
            </Suspense>
          </span>
          <MobileMenu openLabel={t("openMenu")} closeLabel={t("closeMenu")}>
            {links.map((link) => (
              <NavLink key={link.href} href={link.href}>
                {link.label}
              </NavLink>
            ))}
            <Suspense fallback={null}>
              <AccountButton />
            </Suspense>
          </MobileMenu>
        </div>
      </div>
    </header>
  );
}

/** The solid button: "Log in" for visitors, "My account" for logged-in buyers. */
async function AccountButton() {
  const t = await getTranslations("Header");
  const cookieStore = await cookies();
  const isLoggedIn = cookieStore.has(REFRESH_TOKEN_COOKIE);

  return (
    <Link
      href={isLoggedIn ? "/account" : "/login"}
      className="block rounded-sm bg-primary-dark px-5 py-2.5 text-center text-sm font-bold text-text-on-primary shadow-sm transition-colors duration-200 hover:bg-primary-hover"
    >
      {isLoggedIn ? t("account") : t("logIn")}
    </Link>
  );
}
