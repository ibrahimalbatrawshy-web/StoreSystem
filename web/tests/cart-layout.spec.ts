import { test, expect } from "@playwright/test";

for (const width of [375, 1280]) {
  test(
    "checkout stays visible while scrolling cart at " + width,
    async ({ page }) => {
      await page.setViewportSize({ width, height: 720 });
      await page.goto("/");
      await page.getByRole("button", { name: "الضروري فقط" }).click();
      await page.getByRole("button", { name: "جرّب الديمو" }).click();
      const products = page.locator(".products .item:enabled");
      for (let i = 0; i < 9; i++) await products.nth(i).click();
      const cart = page.locator("#cart");
      if (width < 850) await page.locator(".mobile").click();
      else await cart.scrollIntoViewIfNeeded();
      const items = cart.locator(".cart-items");
      const total = cart.locator(".total");
      const top = await total.evaluate((el) => el.getBoundingClientRect().top);
      await items.evaluate((el) => {
        el.scrollTop = el.scrollHeight;
      });
      expect(await items.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
      expect(await total.evaluate((el) => el.getBoundingClientRect().top)).toBe(
        top,
      );
      await expect(cart.locator(".line").last()).toBeInViewport();
      await expect(cart.locator(".pay-mode")).toBeInViewport({ ratio: 1 });
      await cart.locator(".primary").click({ trial: true });
    },
  );
}
