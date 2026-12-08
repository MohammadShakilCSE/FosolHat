import type { Schema } from "@fosolhat/api-client/fetch";
import { getLocale, getTranslations } from "next-intl/server";
import { connection } from "next/server";
import { Notice } from "@/components/Notice";
import { apiClient } from "@/lib/api";

type CatalogCategory = Schema<"CatalogCategoryDto">;

/** Every active product, grouped by category. No prices yet: those come with the weekly price list. */
export async function ProduceList() {
  // Loaded on every visit, so a product the team adds in the admin app shows up straight away.
  await connection();
  const t = await getTranslations();
  const locale = await getLocale();

  let categories: CatalogCategory[] | undefined;
  try {
    const { data } = await apiClient.GET("/catalog");
    categories = data;
  } catch {
    categories = undefined;
  }

  if (categories === undefined) {
    return <Notice text={t("Home.produceError")} />;
  }

  if (categories.length === 0) {
    return <Notice text={t("Home.noProduce")} />;
  }

  return (
    <div className="space-y-8">
      {categories.map((category) => (
        <section key={category.id}>
          <h3 className="mb-3 text-lg font-semibold text-text-primary">
            {locale === "bn" ? category.nameBn : category.nameEn}
          </h3>

          <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-4">
            {category.products.map((product) => {
              const name = locale === "bn" ? product.nameBn : product.nameEn;

              return (
                <li key={product.id} className="flex items-center gap-3 rounded-md border border-border bg-surface p-3 shadow-sm transition-shadow duration-200 hover:shadow-md">
                  <span className="flex size-10 shrink-0 items-center justify-center rounded-full bg-accent-light text-lg font-semibold text-primary-dark">
                    {name.charAt(0)}
                  </span>
                  <span className="min-w-0">
                    <span className="block truncate font-medium">{name}</span>
                    <span className="block text-sm text-text-secondary">{t(`Units.${product.unit}`)}</span>
                  </span>
                </li>
              );
            })}
          </ul>
        </section>
      ))}
    </div>
  );
}
