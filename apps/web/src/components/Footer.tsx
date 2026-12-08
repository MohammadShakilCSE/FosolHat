import { useTranslations } from "next-intl";

export function Footer() {
  const t = useTranslations();

  return (
    <footer className="border-t border-leaf-100 bg-leaf-900 text-leaf-100">
      <div className="mx-auto max-w-5xl px-4 py-6 text-sm">
        <p className="font-semibold text-white">{t("Header.logo")}</p>
        <p>{t("Footer.tagline")}</p>
      </div>
    </footer>
  );
}
