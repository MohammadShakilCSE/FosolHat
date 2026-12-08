import { useTranslations } from "next-intl";

export function Footer() {
  const t = useTranslations();

  return (
    <footer className="border-t border-stone-200 bg-stone-50">
      <div className="mx-auto max-w-5xl px-4 py-6 text-sm text-stone-500">
        <p className="font-semibold text-stone-900">{t("Header.logo")}</p>
        <p>{t("Footer.tagline")}</p>
      </div>
    </footer>
  );
}
