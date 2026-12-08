import type { Schema } from "@fosolhat/api-client/fetch";
import { getLocale, getTranslations } from "next-intl/server";
import { connection } from "next/server";
import { Icon } from "@/components/icons";
import { Notice } from "@/components/Notice";
import { Link } from "@/i18n/navigation";
import { apiClient } from "@/lib/api";

type CatalogCategory = Schema<"CatalogCategoryDto">;
type CatalogProduct = Schema<"CatalogProductDto">;

/** How many products the landing page shows; the rest are on the /produce page. */
const PREVIEW_COUNT = 8;

/**
 * Colours for the product tiles. The cards take them in turn, so a row of cards doesn't look all the same.
 * (Full class names, written out, so Tailwind finds them.)
 */
const TILE_COLORS = [
  "bg-primary-light text-primary-dark",
  "bg-accent-light text-accent-dark",
  "bg-secondary text-primary",
  "bg-primary text-accent-light",
];

/**
 * The active products. No prices yet: those come with the weekly price list.
 * - preview (landing page): the first few products in one grid, and a button to the /produce page.
 * - otherwise (/produce page): every product, grouped by category.
 */
export async function ProduceList({ preview = false }: { preview?: boolean }) {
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

  if (preview) {
    // All products in one list, each with the name of its category.
    const allProducts = categories.flatMap((category) =>
      category.products.map((product) => ({
        product,
        categoryName: locale === "bn" ? category.nameBn : category.nameEn,
      })),
    );

    return (
      <div>
        <ul className="grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-4">
          {allProducts.slice(0, PREVIEW_COUNT).map(({ product, categoryName }, index) => (
            <ProductCard key={product.id} product={product} categoryName={categoryName} colorIndex={index} />
          ))}
        </ul>

        {allProducts.length > PREVIEW_COUNT && (
          <div className="mt-10 text-center">
            <Link
              href="/produce"
              className="inline-flex items-center gap-2 rounded-full bg-primary-dark px-7 py-3.5 font-semibold text-text-on-primary shadow-sm transition-colors duration-200 hover:bg-primary"
            >
              {t("Home.viewAllProduce", { count: allProducts.length })}
              <Icon name="arrowRight" className="size-4" />
            </Link>
          </div>
        )}
      </div>
    );
  }

  return (
    <div className="space-y-12">
      {categories.map((category) => (
        <section key={category.id}>
          {/* Category name, how many products, and a thin line to the edge */}
          <div className="mb-5 flex items-center gap-3">
            <span className="flex size-10 shrink-0 items-center justify-center rounded-full bg-primary-dark text-accent">
              <Icon name="sprout" className="size-5" />
            </span>
            <h2 className="font-display text-2xl font-bold text-primary-dark">
              {locale === "bn" ? category.nameBn : category.nameEn}
            </h2>
            <span className="shrink-0 rounded-full bg-accent-light px-3 py-1 text-xs font-semibold text-accent-dark">
              {t("Home.productCount", { count: category.products.length })}
            </span>
            <span className="hidden h-px flex-1 bg-border sm:block" />
          </div>

          <ul className="grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-4">
            {category.products.map((product, index) => (
              <ProductCard key={product.id} product={product} colorIndex={index} />
            ))}
          </ul>
        </section>
      ))}
    </div>
  );
}

/** One product: its photo (or, without one, a coloured tile with its first letter), then the name and how it is sold. */
async function ProductCard({
  product,
  categoryName,
  colorIndex,
}: {
  product: CatalogProduct;
  /** Shown above the name when the cards aren't grouped by category. */
  categoryName?: string;
  colorIndex: number;
}) {
  const t = await getTranslations("Units");
  const locale = await getLocale();
  const name = locale === "bn" ? product.nameBn : product.nameEn;

  return (
    <li className="group overflow-hidden rounded-lg border border-border bg-surface shadow-sm transition duration-200 hover:-translate-y-1 hover:shadow-md">
      <div
        className={`relative flex h-36 items-center justify-center overflow-hidden ${TILE_COLORS[colorIndex % TILE_COLORS.length]}`}
      >
        {product.imageUrl ? (
          // A plain <img>: the photos come straight from the API, and Next's image optimiser refuses local addresses
          // (localhost) by default. The photos are small (max 5 MB, usually far less) and cached for a year.
          // eslint-disable-next-line @next/next/no-img-element
          <img
            src={product.imageUrl}
            alt={name}
            loading="lazy"
            className="absolute inset-0 size-full object-cover transition-transform duration-300 group-hover:scale-105"
          />
        ) : (
          <>
            <FieldRows />
            <span className="relative font-display text-5xl font-bold transition-transform duration-200 group-hover:scale-110">
              {name.charAt(0)}
            </span>
          </>
        )}
      </div>

      <div className="p-4">
        {categoryName && (
          <p className="mb-1 truncate text-[11px] font-semibold tracking-widest text-primary uppercase">
            {categoryName}
          </p>
        )}
        <p className="truncate font-semibold text-text-primary">{name}</p>
        <p className="mt-1.5 flex items-center gap-1.5 text-sm text-text-secondary">
          <Icon name="basket" className="size-4 shrink-0 text-primary" />
          {t(product.unit)}
        </p>
      </div>
    </li>
  );
}

/** Faint curved lines at the bottom of a tile, like rows in a field. Drawn in the tile's text colour. */
function FieldRows() {
  return (
    <svg viewBox="0 0 200 100" preserveAspectRatio="none" className="absolute inset-0 size-full" aria-hidden="true">
      <g fill="none" stroke="currentColor" strokeOpacity="0.14" strokeWidth="1.5">
        <path d="M-10 70 C 60 58, 140 64, 210 52" />
        <path d="M-10 82 C 60 70, 140 76, 210 64" />
        <path d="M-10 94 C 60 82, 140 88, 210 76" />
      </g>
      <circle cx="172" cy="22" r="9" fill="currentColor" fillOpacity="0.12" />
    </svg>
  );
}
