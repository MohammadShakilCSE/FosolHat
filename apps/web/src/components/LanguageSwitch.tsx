"use client";

import { useLocale, useTranslations } from "next-intl";
import { Link, usePathname } from "@/i18n/navigation";

/** Shows the same page in the other language: /login ⇄ /bn/login. */
export function LanguageSwitch() {
  const t = useTranslations("Header");
  const locale = useLocale();
  const pathname = usePathname();
  const otherLocale = locale === "en" ? "bn" : "en";

  return (
    <Link
      href={pathname}
      locale={otherLocale}
      lang={otherLocale}
      className="rounded-sm px-3 py-2 text-sm font-semibold text-text-secondary transition-colors duration-200 hover:bg-surface-secondary hover:text-primary-dark"
    >
      {t("switchLanguage")}
    </Link>
  );
}
