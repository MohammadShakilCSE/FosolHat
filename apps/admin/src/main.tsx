import { QueryClientProvider } from "@tanstack/react-query";
import { App as AntApp, ConfigProvider } from "antd";
import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { queryClient } from "./api";
import { AppRoutes } from "./App";
import "./index.css";

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <ConfigProvider theme={{ token: { colorPrimary: "#2e7d32" } }}>
        {/* AntApp gives every page message/modal helpers through App.useApp(). */}
        <AntApp>
          <AppRoutes />
        </AntApp>
      </ConfigProvider>
    </QueryClientProvider>
  </StrictMode>,
);