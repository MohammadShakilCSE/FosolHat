import { getLocale, getTranslations } from "next-intl/server";
import { Icon, type IconName } from "@/components/icons";
import { SectionHeading } from "./SectionHeading";

/** The four steps of a week, numbered. */
export async function HowItWorks() {
  const t = await getTranslations("Home");
  const locale = await getLocale();

  const steps: { icon: IconName; title: string; text: string }[] = [
    { icon: "calendar", title: t("step1Title"), text: t("step1Text") },
    { icon: "clipboard", title: t("step2Title"), text: t("step2Text") },
    { icon: "basket", title: t("step3Title"), text: t("step3Text") },
    { icon: "truck", title: t("step4Title"), text: t("step4Text") },
  ];

  return (
    <section id="how-it-works" className="scroll-mt-24">
      <SectionHeading eyebrow={t("howEyebrow")} title={t("howTitle")} />
      <ol className="grid gap-5 sm:grid-cols-2 lg:grid-cols-4">
        {steps.map((step, index) => (
          <li key={step.title} className="rounded-lg border border-border bg-surface p-6 shadow-sm">
            <div className="flex items-center gap-3">
              <span className="flex size-9 items-center justify-center rounded-full bg-primary font-bold text-text-on-primary">
                {/* (1).toLocaleString("bn") shows ১ on Bangla pages. */}
                {(index + 1).toLocaleString(locale)}
              </span>
              <Icon name={step.icon} className="size-6 text-primary-hover" />
            </div>
            <h3 className="mt-4 text-lg font-bold text-text-primary">{step.title}</h3>
            <p className="mt-2 text-text-secondary">{step.text}</p>
          </li>
        ))}
      </ol>
    </section>
  );
}
