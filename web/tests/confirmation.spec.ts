import { test, expect } from "@playwright/test";

test("Dismiss or confirm leaving a nonempty cart", async ({ page }) => {
  await page.goto("/");
  await page.getByText("جرّب الديمو").click();
  await page.getByRole("textbox").fill("QA-0001");
  await page.getByRole("button", { name: /QA-0001/ }).click();
  const home = page.getByText("الرئيسية");
  const dialog = page.getByRole("dialog");
  await home.click();
  await expect(dialog.getByText("إلغاء")).toBeFocused();
  await page.keyboard.press("Escape");
  await expect(home).toBeFocused();
  await home.click();
  await dialog.getByText("إلغاء").click();
  await expect(page.getByLabel("زيادة")).toBeVisible();
  await home.click();
  await dialog.getByText("تفريغ السلة والرجوع").click();
  await expect(page.getByText("جرّب الديمو")).toBeVisible();
});
