import { getTranslations } from "next-intl/server";
import { Container } from "@/components/Container";

/** A full-width dark green band with four big gold numbers. Every number is true by how Fosol Hat works, not a sales figure. */
export async function StatsBand() {
  const t = await getTranslations("Home");

  const stats = [
    { value: t("stat1Value"), label: t("stat1Label") },
    { value: t("stat2Value"), label: t("stat2Label") },
    { value: t("stat3Value"), label: t("stat3Label") },
    { value: t("stat4Value"), label: t("stat4Label") },
  ];

  return (
    <section className="bg-primary-dark">
      <Container className="grid grid-cols-2 gap-x-6 gap-y-10 py-12 lg:grid-cols-4">
        {stats.map((stat) => (
          <div key={stat.label} className="text-center">
            <p className="font-display text-4xl font-semibold text-accent sm:text-5xl">{stat.value}</p>
            <p className="mt-2 text-sm text-secondary-light">{stat.label}</p>
          </div>
        ))}
      </Container>
    </section>
  );
}
