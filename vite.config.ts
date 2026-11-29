import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
export default defineConfig({
  plugins: [react()],
  build: { outDir: "dist" },
  server: { allowedHosts: true },
  test: { environment: "node" },
} as Parameters<typeof defineConfig>[0]);
