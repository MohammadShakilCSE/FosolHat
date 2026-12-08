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
      <section className="rounded-2xl bg-brand-50 px-6 py-10 sm:px-10 sm:py-14">
        <h1 className="max-w-2xl text-3xl leading-tight font-bold text-stone-900 sm:text-5xl">{t("heroTitle")}</h1>
        <p className="mt-4 max-w-xl text-lg text-stone-600">{t("heroText")}</p>
      </section>

      <section>
        <h2 className="mb-4 text-2xl font-bold">{t("cyclesTitle")}</h2>
        <Suspense fallback={<Loading text={t("loading")} />}>
          <CurrentCycles />
        </Suspense>
      </section>

      <section>
        <h2 className="mb-4 text-2xl font-bold">{t("howTitle")}</h2>
        <ol className="grid gap-4 sm:grid-cols-3">
          {steps.map((step, index) => (
            <li key={step.title} className="rounded-2xl border border-stone-200 p-5">
              <span className="flex size-8 items-center justify-center rounded-full bg-brand-600 font-semibold text-white">
                {(index + 1).toLocaleString(locale)}
              </span>
              <h3 className="mt-3 text-lg font-semibold">{step.title}</h3>
              <p className="mt-1 text-stone-600">{step.text}</p>
            </li>
          ))}
        </ol>
      </section>

      <section>
        <h2 className="text-2xl font-bold">{t("produceTitle")}</h2>
        <p className="mb-4 text-stone-500">{t("produceText")}</p>
        <Suspense fallback={<Loading text={t("loading")} />}>
          <ProduceList />
        </Suspense>
      </section>
    </div>
  );
}

function Loading({ text }: { text: string }) {
  return <p className="animate-pulse rounded-2xl bg-stone-50 p-5 text-stone-500">{text}</p>;
}
