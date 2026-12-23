import { test, expect } from "@playwright/test";

for (const width of [320, 375, 851, 1360]) {
  test(
    "Explore monthly sales and customization at " + width,
    async ({ page }) => {
      await page.setViewportSize({ width, height: 830 });
      await page.goto("/");
      for (const en of [false, true]) {
        if (en) await page.getByRole("button", { name: "English" }).click();
        await page.evaluate(() => document.fonts.ready);
        const chart = page.locator(".overview");
        const bars = chart.getByRole("button");
        await expect(bars).toHaveCount(12);
        await bars.nth(0).click();
        await expect(chart.locator(".highlight")).toContainText(
          en ? "January" : "يناير",
        );
        await bars.nth(1).press("Enter");
        await expect(chart.locator(".highlight")).toContainText("9.5%");
        await expect(chart.locator(".highlight")).toContainText("20,564.63");
        await expect(chart.locator("[aria-pressed=true]")).toHaveCount(1);
        expect(
          await page.evaluate(() => document.documentElement.scrollWidth),
        ).toBeLessThanOrEqual(width);
        await page.locator(".custom-link").click();
        await expect(page.locator("#custom h2")).toBeInViewport();
      }
    },
  );
}
