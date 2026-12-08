import { getTranslations } from "next-intl/server";
import { Icon } from "@/components/icons";
import { Link } from "@/i18n/navigation";

/** The top of the landing page: the promise in one line, two buttons, and "a typical week" on the right. */
export async function Hero() {
  const t = await getTranslations("Home");

  const highlights = [t("highlight1"), t("highlight2"), t("highlight3")];
  const week = [
    { day: t("weekDay1"), text: t("weekText1"), icon: "calendar" as const },
    { day: t("weekDay2"), text: t("weekText2"), icon: "clipboard" as const },
    { day: t("weekDay3"), text: t("weekText3"), icon: "sprout" as const },
    { day: t("weekDay4"), text: t("weekText4"), icon: "truck" as const },
  ];

  return (
    <section className="relative overflow-hidden rounded-lg border border-secondary bg-secondary-light px-6 py-12 sm:px-10 lg:py-16">
      {/* Two soft glows in the corners, only for looks. */}
      <div className="pointer-events-none absolute -top-24 -right-24 size-72 rounded-full bg-accent-light blur-3xl" />
      <div className="pointer-events-none absolute -bottom-32 -left-20 size-72 rounded-full bg-primary-light blur-3xl" />

      <div className="relative grid items-center gap-10 lg:grid-cols-[1.15fr_1fr]">
        <div>
          <p className="inline-flex items-center gap-2 rounded-full border border-secondary-dark/60 bg-surface px-3 py-1 text-sm font-semibold text-primary-dark">
            <Icon name="leaf" className="size-4 text-primary-hover" />
            {t("eyebrow")}
          </p>
          <h1 className="mt-5 text-4xl leading-tight font-bold text-text-primary sm:text-5xl lg:text-6xl">
            {t("heroTitle")}
          </h1>
          <p className="mt-5 max-w-xl text-lg text-text-secondary">{t("heroText")}</p>

          <div className="mt-8 flex flex-col gap-3 sm:flex-row">
            <Link
              href="/#this-week"
              className="inline-flex items-center justify-center gap-2 rounded-md bg-primary-dark px-6 py-3 font-bold text-text-on-primary shadow-sm transition-colors duration-200 hover:bg-primary-hover"
            >
              {t("ctaThisWeek")}
              <Icon name="arrowRight" className="size-5" />
            </Link>
            <Link
              href="/#how-it-works"
              className="inline-flex items-center justify-center rounded-md border border-accent bg-surface px-6 py-3 font-bold text-primary-dark transition-colors duration-200 hover:bg-accent-light"
            >
              {t("ctaHowItWorks")}
            </Link>
          </div>

          <ul className="mt-8 flex flex-col gap-2 text-sm font-medium text-text-secondary sm:flex-row sm:flex-wrap sm:gap-x-6">
            {highlights.map((highlight) => (
              <li key={highlight} className="flex items-center gap-2">
                <Icon name="check" className="size-4 text-success" />
                {highlight}
              </li>
            ))}
          </ul>
        </div>

        <div className="rounded-lg border border-border bg-surface p-6 shadow-md">
          <p className="text-sm font-semibold tracking-widest text-text-secondary uppercase">{t("weekCardTitle")}</p>
          <ol className="mt-5 space-y-1">
            {week.map((step, index) => (
              <li key={step.day} className="relative flex gap-4 pb-5 last:pb-0">
                {/* The line that joins the steps, left out after the last one. */}
                {index < week.length - 1 && <span className="absolute top-11 bottom-0 left-5 w-px bg-border" />}
                <span className="flex size-10 shrink-0 items-center justify-center rounded-full bg-primary-light text-primary-dark">
                  <Icon name={step.icon} className="size-5" />
                </span>
                <div>
                  <p className="text-sm font-semibold text-primary-hover">{step.day}</p>
                  <p className="font-semibold text-text-primary">{step.text}</p>
                </div>
              </li>
            ))}
          </ol>
        </div>
      </div>
    </section>
  );
}
