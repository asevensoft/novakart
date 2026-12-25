import { randomBytes } from "node:crypto";
import { fileURLToPath } from "node:url";
import { defineConfig, devices } from "@playwright/test";

const hostname = "127.0.0.1";
const port = 3100;
const baseURL = `http://${hostname}:${port}`;

export default defineConfig({
  testDir: "./tests",
  reporter: [["list"], ["html", { open: "never" }]],
  use: {
    baseURL,
    locale: "en-US",
    screenshot: "only-on-failure",
    trace: "retain-on-failure",
  },
  projects: [{ name: "chromium", use: { ...devices["Desktop Chrome"] } }],
  webServer: {
    name: "NovaKart storefront",
    cwd: fileURLToPath(new URL("../web/", import.meta.url)),
    command: `pnpm run build && node ./node_modules/next/dist/bin/next start --hostname ${hostname} --port ${port}`,
    url: `${baseURL}/en`,
    env: {
      AUTH_SECRET: randomBytes(32).toString("base64url"),
      AUTH_URL: baseURL,
      NEXT_PUBLIC_SITE_URL: baseURL,
    },
    reuseExistingServer: false,
    timeout: 180_000,
    stdout: "pipe",
    gracefulShutdown: { signal: "SIGTERM", timeout: 5_000 },
  },
});
