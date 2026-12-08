"use client";

import type { ReactNode } from "react";
import { Link, usePathname } from "@/i18n/navigation";

/** A link in the header. The link of the page you are on gets an accent underline. */
export function NavLink({ href, children }: { href: string; children: ReactNode }) {
  // usePathname from next-intl gives the path without the language: "/login" on /bn/login too.
  const pathname = usePathname();
  const isActive = pathname === href;

  return (
    <Link
      href={href}
      aria-current={isActive ? "page" : undefined}
      className={`border-b-2 px-2 py-1.5 font-medium transition-colors duration-200 ${
        isActive
          ? "border-accent text-accent-light"
          : "border-transparent text-secondary-light hover:border-accent/60 hover:text-surface"
      }`}
    >
      {children}
    </Link>
  );
}
