import { getTranslations } from "next-intl/server";
import { Icon, type IconName } from "@/components/icons";
import { SectionHeading } from "./SectionHeading";

/** Four short promises, on a quiet band. */
export async function Promises() {
  const t = await getTranslations("Home");

  const promises: { icon: IconName; title: string; text: string }[] = [
    { icon: "leaf", title: t("promise1Title"), text: t("promise1Text") },
    { icon: "handshake", title: t("promise2Title"), text: t("promise2Text") },
    { icon: "shieldCheck", title: t("promise3Title"), text: t("promise3Text") },
    { icon: "refund", title: t("promise4Title"), text: t("promise4Text") },
  ];

  return (
    <section id="promises" className="scroll-mt-24 rounded-lg bg-surface-secondary px-6 py-12 sm:px-10">
      <SectionHeading eyebrow={t("promisesEyebrow")} title={t("promisesTitle")} />
      <div className="grid gap-8 sm:grid-cols-2 lg:grid-cols-4">
        {promises.map((promise) => (
          <div key={promise.title}>
            <span className="flex size-11 items-center justify-center rounded-full border border-accent bg-surface text-primary-dark">
              <Icon name={promise.icon} className="size-5" />
            </span>
            <h3 className="mt-4 font-bold text-text-primary">{promise.title}</h3>
            <p className="mt-1 text-text-secondary">{promise.text}</p>
          </div>
        ))}
      </div>
    </section>
  );
}
