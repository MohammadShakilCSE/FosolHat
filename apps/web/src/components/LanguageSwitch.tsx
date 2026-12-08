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
      className="rounded-full border border-stone-300 px-3 py-1.5 text-sm font-medium text-stone-700 hover:border-stone-400 hover:bg-stone-50"
    >
      {t("switchLanguage")}
    </Link>
  );
}
