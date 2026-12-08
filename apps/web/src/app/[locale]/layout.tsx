import type { Metadata } from "next";
import { hasLocale, NextIntlClientProvider } from "next-intl";
import { getTranslations, setRequestLocale } from "next-intl/server";
import { DM_Sans, Noto_Sans_Bengali, Noto_Serif_Bengali, Playfair_Display } from "next/font/google";
import { notFound } from "next/navigation";
import { Footer } from "@/components/Footer";
import { Header } from "@/components/Header";
import { routing } from "@/i18n/routing";
import "../globals.css";

// Body text: DM Sans (Latin) + Noto Sans Bengali. Big headings: Playfair Display (Latin) + Noto Serif Bengali.
const dmSans = DM_Sans({ subsets: ["latin"], variable: "--font-dm-sans" });
const bengali = Noto_Sans_Bengali({ subsets: ["bengali"], variable: "--font-bengali" });
const playfair = Playfair_Display({ subsets: ["latin"], variable: "--font-playfair" });
const bengaliSerif = Noto_Serif_Bengali({ subsets: ["bengali"], variable: "--font-bengali-serif" });

// Build both languages ahead of time: /  and  /bn.
export function generateStaticParams() {
  return routing.locales.map((locale) => ({ locale }));
}

export async function generateMetadata({ params }: LayoutProps<"/[locale]">): Promise<Metadata> {
  const { locale } = await params;
  const t = await getTranslations({ locale, namespace: "Metadata" });

  return {
    title: t("title"),
    description: t("description"),
  };
}

/** The frame of every page: header, page content, footer. */
export default async function LocaleLayout({ children, params }: LayoutProps<"/[locale]">) {
  const { locale } = await params;
  if (!hasLocale(routing.locales, locale)) {
    notFound();
  }

  // Tells next-intl the language of this request, so pages can be built ahead of time.
  setRequestLocale(locale);

  return (
    <html lang={locale} className={`${dmSans.variable} ${bengali.variable} ${playfair.variable} ${bengaliSerif.variable} antialiased`}>
      <body className="flex min-h-screen flex-col font-sans">
        <NextIntlClientProvider>
          <Header />
          {/* Pages set their own width with <Container>, so a page can also have full-width bands. */}
          <main className="flex-1">{children}</main>
          <Footer />
        </NextIntlClientProvider>
      </body>
    </html>
  );
}
