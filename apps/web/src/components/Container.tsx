import type { ReactNode } from "react";

/** Keeps content to the page width (centred, with side padding). Full-width bands are simply left outside it. */
export function Container({ children, className = "" }: { children: ReactNode; className?: string }) {
  return <div className={`mx-auto w-full max-w-6xl px-4 ${className}`}>{children}</div>;
}
