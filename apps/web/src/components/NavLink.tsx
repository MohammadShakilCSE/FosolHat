"use client";

import type { ReactNode } from "react";
import { Link, usePathname } from "@/i18n/navigation";

/**
 * A text link in the header. The link of the page you are on is bold and dark, with a small gold dot under it.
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
      className={`relative w-fit py-1 text-sm transition-colors duration-200 ${
        isActive
          ? "font-bold text-text-primary after:absolute after:-bottom-1 after:left-1/2 after:size-1.5 after:-translate-x-1/2 after:rounded-full after:bg-accent"
          : "font-medium text-text-secondary hover:text-primary"
      }`}
    >
      {children}
    </Link>
  );
}
