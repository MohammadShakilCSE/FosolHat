import type { Schema } from "@fosolhat/api-client";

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

  const lines = [header, ...rows].map((row) => row.map((cell) => csvCell(String(cell))).join(","));

  // The byte order mark makes Excel read the file as UTF-8, so Bangla names show correctly.
  const blob = new Blob(["﻿" + lines.join("\r\n")], { type: "text/csv;charset=utf-8" });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = `fosolhat-report-${report.openDate}.csv`;
  link.click();
  URL.revokeObjectURL(url);
}

// Quotes a cell when it contains a comma, quote or line break.
function csvCell(value: string): string {
  if (/[",\r\n]/.test(value)) {
    return `"${value.replaceAll('"', '""')}"`;
  }
  return value;
}
