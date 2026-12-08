import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    // The app calls "/api/...". In development Vite forwards those calls to the .NET API,
    // so the browser sees one origin and no CORS setup is needed. In production the reverse proxy does the same.
    proxy: {
      "/api": {
        target: "http://localhost:5080",
        rewrite: (path) => path.replace(/^\/api/, ""),
      },
    },
  },
});