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
      className="rounded-full border border-secondary-dark/60 px-3 py-1.5 text-sm font-medium text-secondary-light transition-colors duration-200 hover:border-accent hover:bg-primary hover:text-text-on-primary"
    >
      {t("switchLanguage")}
    </Link>
  );
}
