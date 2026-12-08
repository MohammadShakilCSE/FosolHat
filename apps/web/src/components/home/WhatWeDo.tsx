import { getTranslations } from "next-intl/server";
import { Icon, type IconName } from "@/components/icons";
import { SectionHeading } from "./SectionHeading";

/** The three groups Fosol Hat works for. Family farm boxes are planned, so they carry a "Coming soon" badge. */
export async function WhatWeDo() {
  const t = await getTranslations("Home");

  const groups: { icon: IconName; title: string; text: string; comingSoon: boolean }[] = [
    { icon: "sprout", title: t("farmersTitle"), text: t("farmersText"), comingSoon: false },
    { icon: "store", title: t("businessTitle"), text: t("businessText"), comingSoon: false },
    { icon: "home", title: t("homesTitle"), text: t("homesText"), comingSoon: true },
  ];

  return (
    <section id="what-we-do" className="scroll-mt-24">
      <SectionHeading eyebrow={t("whatEyebrow")} title={t("whatTitle")} />
      <div className="grid gap-5 md:grid-cols-3">
        {groups.map((group) => (
          <article
            key={group.title}
            className="rounded-lg border border-border bg-surface p-6 shadow-sm transition-shadow duration-200 hover:shadow-md"
          >
            <div className="flex items-center justify-between gap-3">
              <span className="flex size-12 items-center justify-center rounded-md bg-accent-light text-primary-dark">
                <Icon name={group.icon} />
              </span>
              {group.comingSoon && (
                <span className="rounded-full bg-surface-secondary px-3 py-1 text-xs font-semibold text-text-secondary">
                  {t("comingSoon")}
                </span>
              )}
            </div>
            <h3 className="mt-5 text-xl font-bold text-text-primary">{group.title}</h3>
            <p className="mt-2 text-text-secondary">{group.text}</p>
          </article>
        ))}
      </div>
    </section>
  );
}
