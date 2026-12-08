import { hasLocale } from "next-intl";
import { getRequestConfig } from "next-intl/server";
import { routing } from "./routing";

// Runs on the server for every page: picks the language and loads its texts from messages/<locale>.json.
export default getRequestConfig(async ({ requestLocale }) => {
  const requested = await requestLocale;
  const locale = hasLocale(routing.locales, requested) ? requested : routing.defaultLocale;

  return {
    locale,
    messages: (await import(`../../messages/${locale}.json`)).default,
    // Every date and time on the site is shown in Bangladesh time, wherever the visitor is.
    timeZone: "Asia/Dhaka",
  };
});
