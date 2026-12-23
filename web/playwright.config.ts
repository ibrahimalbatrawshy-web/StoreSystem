import { defineConfig } from "@playwright/test";
const baseURL = "http://127.0.0.1:" + (process.env.PORT || "3000");
export default defineConfig({
  testDir: "./tests",
  use: {
    baseURL,
    channel: process.platform === "win32" ? "msedge" : "chromium",
  },
  webServer: [
    {
      command:
        "dotnet run -c Release --no-launch-profile --project ../backend/src/StoreManagement.API",
      port: Number(process.env.DEMO_API_PORT || 5186),
      reuseExistingServer: process.env.REUSE_DEMO_API === "1",
    },
    { command: "npm run start", url: baseURL },
  ],
});
