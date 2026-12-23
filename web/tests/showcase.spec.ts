import { test, expect } from "@playwright/test";
import { chooseFeature } from "./feature-picker";
for (const motion of ["reduce", "no-preference"] as const) {
  test("Device motion respects " + motion, async ({ page }) => {
    await page.emulateMedia({ reducedMotion: motion });
    await page.goto("/#features");
    const stage = page.locator(".device-stage");
    await stage.scrollIntoViewIfNeeded();
    await expect(stage).toHaveAttribute("data-visible", "true");
    const replay = page.locator(".preview-replay");
    await expect(replay).toBeVisible({ visible: motion === "no-preference" });
    for (const frame of ["duo", "mac"]) {
      if (frame === "mac")
        await page
          .getByRole("button", { name: "الديسكتوب", exact: true })
          .click();
      const panel = stage.locator(".hardware-" + frame + " .moving-panel");
      await expect(panel).toHaveCSS(
        "animation-name",
        motion === "reduce" ? "none" : "open-device",
      );
      await panel.evaluate(async (el) => {
        await Promise.all(el.getAnimations().map((a) => a.finished));
      });
      await expect(panel).toHaveCSS("transform", "none");
      if (motion === "no-preference") {
        const original = await panel.elementHandle();
        await replay.click();
        expect(await original?.evaluate((el) => el.isConnected)).toBe(false);
        await expect(panel).toHaveCSS("animation-name", "open-device");
        await panel.evaluate(async (el) => {
          await Promise.all(el.getAnimations().map((a) => a.finished));
        });
      }
      await expect(stage.locator(".fixed-panel")).toHaveCSS(
        "visibility",
        "hidden",
      );
    }
  });
}
test("Swipe changes the preview without opening zoom, tap still enlarges it", async ({
  browser,
}) => {
  const page = await browser.newPage({
    hasTouch: true,
    viewport: { width: 375, height: 810 },
  });
  await page.goto("/#features");
  const stage = page.locator(".device-stage");
  await expect(stage).toHaveAttribute("data-visible", "true");
  await stage.evaluate(async (el) => {
    await Promise.all(
      el.getAnimations({ subtree: true }).map((a) => a.finished),
    );
  });
  const box = (await stage.boundingBox())!;
  const client = await page.context().newCDPSession(page);
  const y = box.y + box.height / 2;
  await client.send("Input.dispatchTouchEvent", {
    type: "touchStart",
    touchPoints: [{ x: 100, y }],
  });
  await client.send("Input.dispatchTouchEvent", {
    type: "touchMove",
    touchPoints: [{ x: 245, y }],
  });
  await client.send("Input.dispatchTouchEvent", {
    type: "touchEnd",
    touchPoints: [],
  });
  await expect(page.locator(".feature-caption h3")).toHaveText(
    "الفواتير والمرتجعات",
  );
  await expect(page.getByRole("dialog")).toBeHidden();
  await stage.tap();
  await expect(page.getByRole("dialog")).toBeVisible();
  await page.close();
});
test("Gallery wraps and follows keyboard direction", async ({ page }) => {
  await page.goto("/#features");
  const stage = page.locator(".device-stage");
  await page.getByRole("button", { name: "الميزة السابقة" }).click();
  await expect(stage).toHaveAccessibleName(/الورديات/);
  await stage.press("ArrowLeft");
  await expect(stage).toHaveAccessibleName(/البيع والباركود/);
  await page.getByRole("button", { name: "English" }).click();
  await stage.press("ArrowRight");
  await expect(stage).toHaveAccessibleName(/Invoices and returns/);
});
for (const width of [375, 1360]) {
  test("Compare full screenshots at " + width, async ({ page }) => {
    await page.setViewportSize({ width, height: 830 });
    await page.goto("/#features");
    await page.locator(".device-stage").click();
    const modal = page.getByRole("dialog");
    const press = (name: string) =>
      modal.getByRole("button", { name, exact: true }).click();
    await press("ويب مطوي");
    await press("الميزة التالية");
    await expect(modal.locator("img")).toHaveAttribute(
      "src",
      "/showcase/folded-invoices.webp",
    );
    await press("Windows");
    await expect(modal.locator("img")).toHaveAttribute(
      "src",
      "/showcase/mac-invoices.webp",
    );
    await page.keyboard.press("ArrowRight");
    await press("ويب مفتوح");
    await press("الحجم الأصلي");
    await expect
      .poll(() => modal.locator("img").evaluate((img) => img.clientWidth))
      .toBe(1869);
    expect(await modal.evaluate((el) => el.scrollWidth <= el.clientWidth)).toBe(
      true,
    );
    await press("احتواء الصورة");
    await press("إغلاق");
    await expect(page.locator(".device-stage")).toHaveAccessibleName(
      /البيع والباركود/,
    );
  });
  test(
    "Device previews keep the current feature at " + width,
    async ({ page }) => {
      await page.setViewportSize({ width, height: 830 });
      await page.goto("/#features");
      const gallery = page.locator("#features");
      await chooseFeature(page, "تحليل المبيعات");
      for (const [label, devices] of [
        ["الديسكتوب", ["mac", "mac-reports"]],
        ["الويب", ["duo", "open-reports", "phone", "folded-reports"]],
      ] as const) {
        await gallery.getByRole("button", { name: label, exact: true }).click();
        for (const device of devices) {
          const img = gallery.locator(
            '.moving-panel img[src="/showcase/' + device + '.webp"]',
          );
          await expect(img).toBeVisible();
          await expect
            .poll(() => img.evaluate((i: HTMLImageElement) => i.naturalWidth))
            .toBeGreaterThan(0);
        }
        await gallery
          .getByRole("button", { name: /تكبير صورة تحليل المبيعات/ })
          .click();
        await expect(page.getByRole("dialog")).toBeVisible();
        await page.keyboard.press("Escape");
        await expect(page.getByRole("dialog")).toBeHidden();
        expect(
          await page.evaluate(() => document.documentElement.scrollWidth),
        ).toBeLessThanOrEqual(width);
      }
    },
  );
}
