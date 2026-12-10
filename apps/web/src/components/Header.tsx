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
 * The header: a full-width white bar that stays at the top while you scroll.
 * Left: logo. Middle (laptop and wider): Home and links to the parts of the home page. Right: language and the gold login button.
 * On phones the links and the button move into the ☰ menu.
 */
export function Header() {
  const t = useTranslations("Header");

  const links = [
    { href: "/", label: t("home") },
    { href: "/#purpose", label: t("purpose") },
    { href: "/#how-it-works", label: t("howItWorks") },
    { href: "/#this-week", label: t("thisWeek") },
    { href: "/produce", label: t("produce") },
    { href: "/farm-boxes", label: t("farmBoxes") },
  ];

  return (
    <header className="sticky top-0 z-20 border-b border-border bg-surface/95 backdrop-blur print:hidden">
      <div className="relative mx-auto flex max-w-6xl items-center gap-3 px-4 py-3.5">
        <Link href="/" className="group flex items-center gap-2.5">
          {/* Placeholder logo until the real one is designed: the first letter of ফসল. */}
          <span className="flex size-9 items-center justify-center rounded-full bg-primary-dark text-lg font-bold text-accent transition-transform duration-200 group-hover:scale-105">
            ফ
          </span>
          {/* Two-tone name: "Fosol" in green, "Hat" in gold. */}
          <span className="font-display text-xl font-bold">
            <span className="text-primary-dark">{t("logoFirst")}</span>{" "}
            <span className="text-accent-dark">{t("logoSecond")}</span>
          </span>
        </Link>

        <nav className="mx-auto hidden items-center gap-8 lg:flex">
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

/** The gold pill button: "Log in" for visitors, "My account" for logged-in buyers. */
async function AccountButton() {
  const t = await getTranslations("Header");
  const cookieStore = await cookies();
  const isLoggedIn = cookieStore.has(REFRESH_TOKEN_COOKIE);

  return (
    <Link
      href={isLoggedIn ? "/account" : "/login"}
      className="block rounded-full bg-accent px-5 py-2.5 text-center text-sm font-semibold text-text-primary shadow-sm transition-colors duration-200 hover:bg-accent-light"
    >
      {isLoggedIn ? t("account") : t("logIn")}
    </Link>
  );
}
