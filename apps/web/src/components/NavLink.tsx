"use client";

import type { ReactNode } from "react";
import { Link, usePathname } from "@/i18n/navigation";

/**
 * A text link in the header. The link of the page you are on gets an accent underline.
 * Links to a part of the home page ("/#produce") are never marked: only real pages are.
 */
export function NavLink({ href, children, onClick }: { href: string; children: ReactNode; onClick?: () => void }) {
  // usePathname from next-intl gives the path without the language: "/login" on /bn/login too.
  const pathname = usePathname();
  const isActive = pathname === href;

  return (
    <Link
      href={href}
      onClick={onClick}
      aria-current={isActive ? "page" : undefined}
      className={`w-fit border-b-2 py-1 text-sm font-semibold transition-colors duration-200 ${
        isActive
          ? "border-accent text-primary-dark"
          : "border-transparent text-text-secondary hover:border-accent/50 hover:text-primary-dark"
      }`}
    >
      {children}
    </Link>
  );
}
