import { useTranslations } from "next-intl";
import { Container } from "@/components/Container";
import { Link } from "@/i18n/navigation";

export default function NotFoundPage() {
  const t = useTranslations("NotFound");

  return (
    <Container className="py-10 sm:py-14">
      <div className="mx-auto max-w-md py-10 text-center">
        <h1 className="text-2xl font-bold">{t("title")}</h1>
        <p className="mt-2 text-text-secondary">{t("text")}</p>
        <Link
          href="/"
          className="mt-6 inline-block rounded-md bg-primary px-5 py-3 font-bold text-text-on-primary shadow-sm transition-colors duration-200 hover:bg-primary-hover"
        >
          {t("home")}
        </Link>
      </div>
    </Container>
  );
}
