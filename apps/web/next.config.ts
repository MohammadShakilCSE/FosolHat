import type { NextConfig } from "next";
import createNextIntlPlugin from "next-intl/plugin";

const nextConfig: NextConfig = {
  cacheComponents: true,
  partialPrefetching: true,

  // The API client package is TypeScript source, so Next.js must compile it.
  transpilePackages: ["@fosolhat/api-client"],

  experimental: {
    // Complaint photos (up to 5 MB) go through a server action; the default limit is 1 MB.
    serverActions: { bodySizeLimit: "6mb" },
  },

  turbopack: {
    rules: {
      "*.css": { loaders: ["@tailwindcss/turbopack"], as: "*.css" },
    },
  },
};

// Tells next-intl where the translations are loaded: src/i18n/request.ts.
const withNextIntl = createNextIntlPlugin("./src/i18n/request.ts");

export default withNextIntl(nextConfig);
