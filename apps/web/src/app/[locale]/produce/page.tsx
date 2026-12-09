import { getTranslations, setRequestLocale } from "next-intl/server";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { ProduceList } from "@/components/home/ProduceList";
import { Icon } from "@/components/icons";
import { Link } from "@/i18n/navigation";

/** Every product we sell, grouped by category. The landing page shows only the first few and links here. */
export default async function ProducePage({ params }: PageProps<"/[locale]/produce">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("Home");
  const tHeader = await getTranslations("Header");
  const tOrder = await getTranslations("Order");

  return (
    <Container className="py-12 sm:py-16">
      <Link
        href="/"
        className="inline-flex items-center gap-1.5 text-sm font-medium text-text-secondary transition-colors hover:text-primary-dark"
      >
        <Icon name="arrowRight" className="size-4 rotate-180" />
        {tHeader("home")}
      </Link>

      <div className="mt-6 mb-12 max-w-2xl">
        <p className="flex items-center gap-2 text-xs font-semibold tracking-widest text-primary uppercase">
          <span className="size-1.5 rounded-full bg-accent" />
          {tHeader("produce")}
        </p>
        <h1 className="mt-3 font-display text-4xl leading-tight font-bold text-primary-dark sm:text-5xl">
          {t("produceTitle")}
        </h1>
        <p className="mt-3 text-lg text-text-secondary">{t("produceText")}</p>
        <Link
          href="/order"
          className="mt-6 inline-flex items-center gap-2 rounded-full bg-primary-dark px-7 py-3.5 font-semibold text-text-on-primary shadow-sm transition-colors duration-200 hover:bg-primary"
        >
          {tOrder("orderNow")}
          <Icon name="arrowRight" className="size-4" />
        </Link>
      </div>

      {/* The product list comes from the API on every visit, so it streams in. */}
      <Suspense
        fallback={
          <p className="animate-pulse rounded-lg bg-surface-secondary p-5 text-text-secondary">{t("loading")}</p>
        }
      >
        <ProduceList />
      </Suspense>
    </Container>
  );
}
