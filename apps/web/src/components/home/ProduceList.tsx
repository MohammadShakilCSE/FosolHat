import type { Schema } from "@fosolhat/api-client/fetch";
import { getFormatter, getLocale, getTranslations } from "next-intl/server";
import { cookies } from "next/headers";
import { connection } from "next/server";
import { Icon } from "@/components/icons";
import { Notice } from "@/components/Notice";
import { Link } from "@/i18n/navigation";
import { ACCESS_TOKEN_COOKIE } from "@/auth/cookies";
import { apiClient } from "@/lib/api";
import { takaFormat } from "@/lib/money";
import { loadMyOrganization } from "@/organizations/load";

type CatalogCategory = Schema<"CatalogCategoryDto">;
type CatalogProduct = Schema<"CatalogProductDto">;
type Market = Schema<"Market">;

// Visitors, and buyers who haven't set up their business yet, see Dhaka prices.
const DEFAULT_MARKET: Market = "Dhaka";

/** What the produce list shows: the products, and the cut-off of the week whose prices they carry (if any). */
interface Produce {
  categories: CatalogCategory[];
  /** The cut-off of the cycle these prices belong to, or null when the products are shown without prices. */
  pricedUntil: string | null;
}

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
 * The active products with this week's prices.
 * - preview (landing page): the first few products in one grid, and a button to the /produce page.
 * - otherwise (/produce page): every product, grouped by category.
 */
export async function ProduceList({ preview = false }: { preview?: boolean }) {
  // Loaded on every visit, so a product the team adds in the admin app shows up straight away.
  await connection();
  const t = await getTranslations();
  const locale = await getLocale();

  const format = await getFormatter();

  let produce: Produce | undefined;
  try {
    produce = await loadProduce(await marketOfVisitor());
  } catch {
    produce = undefined;
  }

  if (produce === undefined) {
    return <Notice text={t("Home.produceError")} />;
  }

  const { categories, pricedUntil } = produce;
  if (categories.length === 0) {
    return <Notice text={t("Home.noProduce")} />;
  }

  // One line above the cards: until when these prices hold, or that this week's prices aren't out yet.
  const priceNote =
    pricedUntil !== null ? (
      <p className="mb-6 inline-flex items-center gap-2 rounded-full bg-accent-light px-4 py-2 text-sm font-medium text-primary-dark">
        <Icon name="basket" className="size-4 shrink-0 text-accent-dark" />
        {t("Home.pricesFor", {
          cutoff: format.dateTime(new Date(pricedUntil), { weekday: "long", hour: "numeric", minute: "2-digit" }),
        })}
      </p>
    ) : (
      <div className="mb-6">
        <Notice text={t("Home.pricesNotYet")} />
      </div>
    );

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
        {priceNote}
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
    <div>
      {priceNote}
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
    </div>
  );
}

/**
 * This week's products and prices: the published price list of the cycle taking orders with the earliest cut-off.
 * Between cycles, or before the week's price list is published, every active product is shown without a price,
 * so the page never looks empty. Throws when the API can't be reached.
 */
async function loadProduce(market: Market): Promise<Produce> {
  const cycles = await apiClient.GET("/cycles/current");
  if (cycles.data === undefined) {
    throw new Error("Could not load the current cycles.");
  }

  const currentCycle = cycles.data[0];
  if (currentCycle !== undefined) {
    const priced = await apiClient.GET("/catalog", {
      params: { query: { cycleId: currentCycle.id, market } },
    });
    if (priced.data === undefined) {
      throw new Error("Could not load this week's prices.");
    }
    // Empty = no price list published for this cycle yet: fall through to the list without prices.
    if (priced.data.length > 0) {
      return { categories: priced.data, pricedUntil: currentCycle.cutoffAt };
    }
  }

  const unpriced = await apiClient.GET("/catalog");
  if (unpriced.data === undefined) {
    throw new Error("Could not load the produce list.");
  }
  return { categories: unpriced.data, pricedUntil: null };
}

/** A logged-in buyer sees their organization's market (HubLocal near a village hub); everyone else Dhaka. */
async function marketOfVisitor(): Promise<Market> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (accessToken === undefined) {
    return DEFAULT_MARKET;
  }

  const myOrganization = await loadMyOrganization(accessToken);
  if (myOrganization.kind === "found") {
    return myOrganization.organization.market;
  }
  return DEFAULT_MARKET;
}

/**
 * One product: its photo (or, without one, a coloured tile with its first letter), then the name and either
 * this week's price per unit ("৳60 / kg") or, without a price, how it is sold ("by the kg").
 */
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
  const t = await getTranslations();
  const format = await getFormatter();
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
        {product.buyerPrice !== null && product.buyerPrice !== undefined ? (
          <p className="mt-1.5 flex items-baseline gap-1.5">
            <span className="font-display text-xl font-bold text-primary-dark">
              {format.number(product.buyerPrice, takaFormat(product.buyerPrice))}
            </span>
            <span className="text-sm text-text-secondary">{t(`PerUnit.${product.unit}`)}</span>
          </p>
        ) : (
          <p className="mt-1.5 flex items-center gap-1.5 text-sm text-text-secondary">
            <Icon name="basket" className="size-4 shrink-0 text-primary" />
            {t(`Units.${product.unit}`)}
          </p>
        )}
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
