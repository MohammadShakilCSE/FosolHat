import { defineRouting } from "next-intl/routing";

// English is the default and has no prefix (/, /login). Bangla pages start with /bn (/bn, /bn/login).
// Only the URL decides the language: no guessing from the browser, no remembered choice, so / is always English.
export const routing = defineRouting({
  locales: ["en", "bn"],
  defaultLocale: "en",
  localePrefix: "as-needed",
  localeDetection: false,
});

export type Locale = (typeof routing.locales)[number];
