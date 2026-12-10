/** Saves rows as a CSV file (opens in Excel or Google Sheets). The first row is the header. */
export function downloadCsv(fileName: string, header: string[], rows: (string | number)[][]) {
  const lines = [header, ...rows].map((row) => row.map((cell) => csvCell(String(cell))).join(","));

  // The byte order mark makes Excel read the file as UTF-8, so Bangla names show correctly.
  const blob = new Blob(["﻿" + lines.join("\r\n")], { type: "text/csv;charset=utf-8" });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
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
