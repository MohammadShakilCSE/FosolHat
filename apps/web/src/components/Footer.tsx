import { useTranslations } from "next-intl";

export function Footer() {
  const t = useTranslations();

  return (
    <footer className="border-t border-border bg-surface-secondary print:hidden">
      <div className="mx-auto max-w-6xl px-4 py-6 text-sm text-text-secondary">
        <p className="font-semibold text-text-primary">{t("Header.logo")}</p>
        <p>{t("Footer.tagline")}</p>
      </div>
    </footer>
  );
}
