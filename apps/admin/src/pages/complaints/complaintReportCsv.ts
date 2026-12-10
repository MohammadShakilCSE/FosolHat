import type { Schema } from "@fosolhat/api-client";
import { downloadCsv } from "../../common/csv";

type ComplaintReport = Schema<"ComplaintReportDto">;

/** Saves the report's product rows as a CSV file. */
export function downloadComplaintProductsCsv(report: ComplaintReport) {
  const header = [
    "Product",
    "Product (Bangla)",
    "Unit",
    "Complaints",
    "Complained quantity",
    "Delivered quantity",
    "Complaint rate (%)",
    "Bad quality",
    "Damaged",
    "Short weight",
    "Other",
    "Credited (BDT)",
  ];
  const rows = report.products.map((p) => [
    p.productNameEn,
    p.productNameBn,
    p.unit,
    p.complaints,
    p.quantity,
    p.deliveredQuantity,
    p.complaintRatePercent ?? "",
    p.badQuality,
    p.damaged,
    p.shortWeight,
    p.other,
    p.creditedAmount,
  ]);
  downloadCsv(`fosolhat-complaints-products-${report.from}-to-${report.to}.csv`, header, rows);
}

/** Saves the report's farmer rows as a CSV file. */
export function downloadComplaintFarmersCsv(report: ComplaintReport) {
  const header = ["Farmer", "Village", "Phone", "Hub", "Products", "Only source", "Possible source"];
  const rows = report.farmers.map((f) => [
    f.farmerName,
    f.village,
    f.farmerPhone,
    f.hubName,
    f.products.join(", "),
    f.onlySource,
    f.complaints,
  ]);
  downloadCsv(`fosolhat-complaints-farmers-${report.from}-to-${report.to}.csv`, header, rows);
}
