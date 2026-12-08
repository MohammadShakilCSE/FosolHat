import { getTranslations } from "next-intl/server";
import { Icon } from "@/components/icons";
import { SectionHeading } from "./SectionHeading";

/** Why Fosol Hat exists: the problem today, and what we change. */
export async function Purpose() {
  const t = await getTranslations("Home");

  return (
    <section id="purpose" className="scroll-mt-24">
      <div className="grid gap-10 lg:grid-cols-2 lg:items-center">
        <div>
          <SectionHeading eyebrow={t("purposeEyebrow")} title={t("purposeTitle")} />
          <div className="space-y-4 text-lg text-text-secondary">
            <p>{t("purposeText1")}</p>
            <p>{t("purposeText2")}</p>
          </div>
        </div>

        <figure className="relative rounded-lg bg-primary-dark p-8 text-text-on-primary shadow-md sm:p-10">
          <Icon name="leaf" className="size-10 text-accent" />
          <blockquote className="mt-5 font-display text-2xl leading-snug font-semibold sm:text-3xl">{t("purposeQuote")}</blockquote>
          <figcaption className="mt-6 text-sm font-semibold tracking-widest text-accent-light uppercase">
            Fosol Hat · ফসল হাট
          </figcaption>
        </figure>
      </div>
    </section>
  );
}
