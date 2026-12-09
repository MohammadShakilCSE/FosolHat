import type { Schema } from "@fosolhat/api-client";

type Allocation = Schema<"AllocationDto">;
type ProductDemand = Schema<"ProductDemandDto">;

/** One product in the "Ordered vs planned" table. */
export interface SupplyRow {
  productId: string;
  productNameEn: string;
  productNameBn: string;
  unit: string;
  /** What buyers ordered. */
  ordered: number;
  /** What farmers are asked to supply. */
  planned: number;
  /** What was weighed in as grade A or B. */
  harvested: number;
}

/** Puts buyers' demand and farmers' allocations side by side, one row per product, sorted by English name. */
export function buildSupplyRows(demand: ProductDemand[], allocations: Allocation[]): SupplyRow[] {
  const rows = new Map<string, SupplyRow>();

  for (const item of demand) {
    rows.set(item.productId, {
      productId: item.productId,
      productNameEn: item.productNameEn,
      productNameBn: item.productNameBn,
      unit: item.unit,
      ordered: item.totalQuantity,
      planned: 0,
      harvested: 0,
    });
  }

  for (const allocation of allocations) {
    let row = rows.get(allocation.productId);
    if (row === undefined) {
      // Planned but nobody ordered it (yet).
      row = {
        productId: allocation.productId,
        productNameEn: allocation.productNameEn,
        productNameBn: allocation.productNameBn,
        unit: allocation.unit,
        ordered: 0,
        planned: 0,
        harvested: 0,
      };
      rows.set(allocation.productId, row);
    }

    row.planned = round(row.planned + allocation.quantity);
    row.harvested = round(row.harvested + allocation.harvestedGradeA + allocation.harvestedGradeB);
  }

  return [...rows.values()].sort((a, b) => a.productNameEn.localeCompare(b.productNameEn));
}

// Adding decimals like 0.1 + 0.2 gives 0.30000000000000004; quantities have at most 3 decimals.
function round(value: number): number {
  return Math.round(value * 1000) / 1000;
}
