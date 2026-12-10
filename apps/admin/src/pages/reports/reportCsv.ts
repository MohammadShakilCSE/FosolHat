import type { Schema } from "@fosolhat/api-client";
import { downloadCsv } from "../../common/csv";

type CycleReport = Schema<"CycleReportDto">;

/** Saves the report's product rows as a CSV file (opens in Excel or Google Sheets). */
export function downloadProductsCsv(report: CycleReport) {
  const header = [
    "Product",
    "Product (Bangla)",
    "Unit",
    "Ordered",
    "Delivered",
    "Sales (BDT)",
    "Bought",
    "Rejected",
    "Paid to farmers (BDT)",
    "Gross margin (BDT)",
  ];

  const rows = report.products.map((p) => [
    p.nameEn,
    p.nameBn,
    p.unit,
    p.orderedQuantity,
    p.deliveredQuantity,
    p.sales,
    p.boughtQuantity,
    p.rejectedQuantity,
    p.farmerPurchases,
    p.grossMargin,
  ]);

  downloadCsv(`fosolhat-report-${report.openDate}.csv`, header, rows);
}
