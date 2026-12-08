import { getTranslations } from "next-intl/server";
import { Icon } from "@/components/icons";
import { Link } from "@/i18n/navigation";

/** The closing band: one sentence and one button to log in. */
export async function CallToAction() {
  const t = await getTranslations("Home");

  return (
    <section className="relative overflow-hidden rounded-lg bg-primary-dark px-6 py-12 text-center sm:px-10 sm:py-16">
      <div className="pointer-events-none absolute -top-20 left-1/2 size-72 -translate-x-1/2 rounded-full bg-primary blur-3xl" />
      <div className="relative">
        <h2 className="font-display text-3xl font-bold text-text-on-primary sm:text-4xl">{t("ctaTitle")}</h2>
        <p className="mx-auto mt-3 max-w-xl text-lg text-secondary-light">{t("ctaText")}</p>
        <Link
          href="/login"
          className="mt-8 inline-flex items-center gap-2 rounded-full bg-accent px-7 py-3.5 font-semibold text-text-primary shadow-md transition-colors duration-200 hover:bg-accent-light"
        >
          {t("ctaButton")}
          <Icon name="arrowRight" className="size-5" />
        </Link>
      </div>
    </section>
  );
}
