import { getTranslations, setRequestLocale } from "next-intl/server";
import { Suspense } from "react";
import { Container } from "@/components/Container";
import { CallToAction } from "@/components/home/CallToAction";
import { CurrentCycles } from "@/components/home/CurrentCycles";
import { Hero } from "@/components/home/Hero";
import { HowItWorks } from "@/components/home/HowItWorks";
import { ProduceList } from "@/components/home/ProduceList";
import { Promises } from "@/components/home/Promises";
import { Purpose } from "@/components/home/Purpose";
import { SectionHeading } from "@/components/home/SectionHeading";
import { StatsBand } from "@/components/home/StatsBand";
import { WhatWeDo } from "@/components/home/WhatWeDo";

/**
 * The landing page: who we are and why, how a week works, and what is on offer now.
 * Each section is its own component in components/home/. The texts are built ahead of time;
 * the cycles and the produce list come from the API on every visit and stream in (the Suspense boxes).
 * The section ids are the targets of the header links ("/#how-it-works"); scroll-mt keeps the heading below the header.
 */
export default async function HomePage({ params }: PageProps<"/[locale]">) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations("Home");
  const tHeader = await getTranslations("Header");

  return (
    <>
      <Hero />
      {/* The stats band runs the full width of the screen, so it sits outside the Container. */}
      <StatsBand />

      <Container className="space-y-20 py-20 sm:space-y-28 sm:py-28">
        <Purpose />
        <WhatWeDo />
        <HowItWorks />

        <section id="this-week" className="scroll-mt-24">
          <SectionHeading eyebrow={tHeader("thisWeek")} title={t("cyclesTitle")} />
          <Suspense fallback={<Loading text={t("loading")} />}>
            <CurrentCycles />
          </Suspense>
        </section>

        <Promises />

        <section id="produce" className="scroll-mt-24">
          <SectionHeading eyebrow={tHeader("produce")} title={t("produceTitle")} text={t("produceText")} />
          <Suspense fallback={<Loading text={t("loading")} />}>
            <ProduceList preview />
          </Suspense>
        </section>

        <CallToAction />
      </Container>
    </>
  );
}

function Loading({ text }: { text: string }) {
  return <p className="animate-pulse rounded-lg bg-surface-secondary p-5 text-text-secondary">{text}</p>;
}
