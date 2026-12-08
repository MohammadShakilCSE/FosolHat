"use client";

import { useState, type ReactNode } from "react";

/**
 * The ☰ button on phones. It opens a panel under the header with the same links as the desktop header.
 * The links come in as children, so they can be built on the server (the login link reads a cookie).
 */
export function MobileMenu({ openLabel, closeLabel, children }: { openLabel: string; closeLabel: string; children: ReactNode }) {
  const [isOpen, setIsOpen] = useState(false);

  return (
    <div className="md:hidden">
      <button
        type="button"
        onClick={() => setIsOpen(!isOpen)}
        aria-expanded={isOpen}
        aria-label={isOpen ? closeLabel : openLabel}
        className="flex size-10 items-center justify-center rounded-md border border-border bg-surface text-text-primary transition-colors duration-200 hover:bg-surface-secondary"
      >
        {isOpen ? <CloseIcon /> : <MenuIcon />}
      </button>

      {isOpen && (
        // A click on any link inside closes the panel (the click bubbles up to this div).
        <div
          onClick={() => setIsOpen(false)}
          className="absolute inset-x-0 top-full mt-2 flex flex-col gap-4 rounded-lg border border-border bg-surface p-5 shadow-md"
        >
          {children}
        </div>
      )}
    </div>
  );
}

function MenuIcon() {
  return (
    <svg width="20" height="20" viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" aria-hidden="true">
      <path d="M3 5h14M3 10h14M3 15h14" />
    </svg>
  );
}

function CloseIcon() {
  return (
    <svg width="20" height="20" viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" aria-hidden="true">
      <path d="M5 5l10 10M15 5L5 15" />
    </svg>
  );
}
