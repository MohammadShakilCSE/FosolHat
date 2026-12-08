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
      className="rounded-full border border-leaf-200 px-3 py-1.5 text-sm font-medium text-leaf-800 hover:border-leaf-500"
    >
      {t("switchLanguage")}
    </Link>
  );
}
