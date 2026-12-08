import { getTranslations, setRequestLocale } from "next-intl/server";
import { Suspense } from "react";
import { CurrentCycles } from "@/components/home/CurrentCycles";
import { ProduceList } from "@/components/home/ProduceList";

/**
 * The home page. The texts are built ahead of time; the cycles and the produce list
 * are loaded from the API on every visit and stream in when ready (the Suspense boxes).
 */
export default async function HomePage({ params }: PageProps<"/[locale]">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("Home");

  const steps = [
    { title: t("step1Title"), text: t("step1Text") },
    { title: t("step2Title"), text: t("step2Text") },
    { title: t("step3Title"), text: t("step3Text") },
  ];

  return (
    <div className="space-y-12">
      <section className="rounded-lg border border-secondary bg-secondary-light px-6 py-10 sm:px-10 sm:py-14">
        <h1 className="max-w-2xl text-3xl leading-tight font-bold text-text-primary sm:text-5xl">{t("heroTitle")}</h1>
        <p className="mt-4 max-w-xl text-lg text-text-secondary">{t("heroText")}</p>
      </section>

      <section id="this-week" className="scroll-mt-24">
        <h2 className="mb-4 text-2xl font-bold">{t("cyclesTitle")}</h2>
        <Suspense fallback={<Loading text={t("loading")} />}>
          <CurrentCycles />
        </Suspense>
      </section>

      {/* The ids are the targets of the header links ("/#how-it-works"); scroll-mt keeps the heading below the header. */}
      <section id="how-it-works" className="scroll-mt-24">
        <h2 className="mb-4 text-2xl font-bold">{t("howTitle")}</h2>
        <ol className="grid gap-4 sm:grid-cols-3">
          {steps.map((step, index) => (
            <li key={step.title} className="rounded-lg border border-border bg-surface p-5 shadow-sm">
              <span className="flex size-8 items-center justify-center rounded-full bg-primary font-semibold text-text-on-primary">
                {(index + 1).toLocaleString(locale)}
              </span>
              <h3 className="mt-3 text-lg font-semibold">{step.title}</h3>
              <p className="mt-1 text-text-secondary">{step.text}</p>
            </li>
          ))}
        </ol>
      </section>

      <section id="produce" className="scroll-mt-24">
        <h2 className="text-2xl font-bold">{t("produceTitle")}</h2>
        <p className="mb-4 text-text-secondary">{t("produceText")}</p>
        <Suspense fallback={<Loading text={t("loading")} />}>
          <ProduceList />
        </Suspense>
      </section>
    </div>
  );
}

function Loading({ text }: { text: string }) {
  return <p className="animate-pulse rounded-lg bg-surface-secondary p-5 text-text-secondary">{text}</p>;
}
