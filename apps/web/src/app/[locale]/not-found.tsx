import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";

export default function NotFoundPage() {
  const t = useTranslations("NotFound");

  return (
    <div className="mx-auto max-w-md py-10 text-center">
      <h1 className="text-2xl font-bold">{t("title")}</h1>
      <p className="mt-2 text-soil-muted">{t("text")}</p>
      <Link href="/" className="mt-6 inline-block rounded-xl bg-leaf-600 px-5 py-3 font-semibold text-white">
        {t("home")}
      </Link>
    </div>
  );
}
