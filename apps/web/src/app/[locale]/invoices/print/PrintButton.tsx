"use client";

/** Opens the browser's print dialog, where the buyer can also choose "Save as PDF". Hidden on the printed page. */
export function PrintButton({ label }: { label: string }) {
  return (
    <button
      type="button"
      onClick={() => window.print()}
      className="rounded-md bg-primary px-6 py-3 font-semibold text-text-on-primary transition-colors duration-200 hover:bg-primary-hover print:hidden"
    >
      {label}
    </button>
  );
}
