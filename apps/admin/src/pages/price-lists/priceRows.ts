import type { Schema } from "@fosolhat/api-client";
import { formatTaka } from "../../common/format";

type PriceItem = Schema<"PriceItemDto">;
type Product = Schema<"ProductDto">;
type ProductUnit = Schema<"ProductUnit">;

/** The three numbers of one row while they are being typed. null = the box is empty. */
export interface PriceInput {
  farmerPrice: number | null;
  buyerPrice: number | null;
  gradeAPremiumPercent: number | null;
}

/** One table row: an active product, or a product already on the list (which may have been deactivated since). */
export interface Row {
  productId: string;
  nameEn: string;
  nameBn: string;
  unit: ProductUnit;
  isActive: boolean;
  /** The saved price, or undefined when the product isn't on the list. */
  item: PriceItem | undefined;
}

/**
 * The rows to show: every product on the list, plus (while editing) every active product that isn't on it yet,
 * so a new product can be priced by typing into its row. Sorted by English name.
 */
export function buildRows(items: PriceItem[], activeProducts: Product[], includeUnpriced: boolean): Row[] {
  const activeIds = new Set<string>();
  for (const product of activeProducts) {
    activeIds.add(product.id);
  }

  const rows: Row[] = [];
  const pricedIds = new Set<string>();

  for (const item of items) {
    pricedIds.add(item.productId);
    rows.push({
      productId: item.productId,
      nameEn: item.productNameEn,
      nameBn: item.productNameBn,
      unit: item.unit,
      // /admin/products returns active products only, so a product on the list but not in it was deactivated.
      isActive: activeIds.has(item.productId),
      item: item,
    });
  }

  if (includeUnpriced) {
    for (const product of activeProducts) {
      if (!pricedIds.has(product.id)) {
        rows.push({
          productId: product.id,
          nameEn: product.nameEn,
          nameBn: product.nameBn,
          unit: product.unit,
          isActive: true,
          item: undefined,
        });
      }
    }
  }

  rows.sort((a, b) => a.nameEn.localeCompare(b.nameEn));
  return rows;
}

/** The saved prices of a row as input values, or empty boxes when the product isn't on the list. */
export function savedInput(row: Row): PriceInput {
  if (row.item === undefined) {
    return { farmerPrice: null, buyerPrice: null, gradeAPremiumPercent: null };
  }

  return {
    farmerPrice: row.item.farmerPrice,
    buyerPrice: row.item.buyerPrice,
    gradeAPremiumPercent: row.item.gradeAPremiumPercent,
  };
}

/** True if the user typed something that differs from the saved price. undefined = nothing typed in this row. */
export function isChanged(row: Row, typed: PriceInput | undefined): boolean {
  if (typed === undefined) {
    return false;
  }

  if (row.item === undefined) {
    return typed.farmerPrice !== null || typed.buyerPrice !== null || typed.gradeAPremiumPercent !== null;
  }

  // An empty premium box means "no premium", the same as a saved 0.
  let typedPremium = typed.gradeAPremiumPercent;
  if (typedPremium === null) {
    typedPremium = 0;
  }

  return (
    typed.farmerPrice !== row.item.farmerPrice ||
    typed.buyerPrice !== row.item.buyerPrice ||
    typedPremium !== row.item.gradeAPremiumPercent
  );
}

/** A taka amount, or "–" when there is none. */
export function showTaka(value: number | undefined): string {
  if (value === undefined) {
    return "–";
  }
  return formatTaka(value);
}

/**
 * The same rules as the API (PriceList.SetItem), checked first so the user gets a quick, clear message.
 * Returns the problem as a sentence, or null when the prices are fine.
 */
export function checkPrices(farmerPrice: number, buyerPrice: number): string | null {
  if (farmerPrice <= 0 || buyerPrice <= 0) {
    return "prices must be more than 0.";
  }

  if (buyerPrice < farmerPrice) {
    return "the buyer price can't be lower than the farmer price.";
  }

  return null;
}
