import { test, expect } from "@playwright/test";

test("English persists and switching preserves an unposted invoice", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  const fits = async () =>
    expect(
      await page.evaluate(() => document.documentElement.scrollWidth),
    ).toBeLessThanOrEqual(375);
  await page.goto("/");
  await button("English").click();
  await expect(page.locator("html")).toHaveAttribute("dir", "ltr");
  await expect(page.locator("html")).toHaveAttribute("lang", "en");
  await fits();
  await button("Try the demo").click();
  await page.getByLabel("Search", { exact: true }).fill("QA-0001");
  await page.getByRole("button", { name: /QA-0001/ }).click();
  await button("Increase").click();
  await button("Card").click();
  await fits();
  await button("العربية").click();
  await expect(button("بطاقة")).toHaveAttribute("aria-pressed", "true");
  await expect(page.locator("html")).toHaveAttribute("dir", "rtl");
  await button("English").click();
  await page.reload();
  await expect(button("Card")).toHaveAttribute("aria-pressed", "true");
  await expect(page.locator("#cart .total")).toContainText("22.22 EGP");
  await button("Record card sale").click();
  await expect(page.getByRole("dialog")).toHaveAttribute("dir", "ltr");
  await button("Confirm payment").click();
  await button("View invoice").click();
  await expect(button("Print")).toBeVisible();
  await fits();
  for (const name of [
    "Dashboard",
    "Inventory",
    "Credit",
    "Purchases",
    "Cash drawer",
    "Activity log",
  ]) {
    await page
      .getByRole("navigation", { name: "Store sections" })
      .getByRole("button", { name, exact: true })
      .click();
    await expect(
      page.getByRole("heading", { name, exact: true }).first(),
    ).toBeVisible();
    await fits();
  }
  await page.getByLabel("Search activity").fill("Card sale");
  await expect(page.getByText("Card sale", { exact: true })).toBeVisible();
  await button("العربية").click();
  await expect(page.getByLabel("بحث في سجل العمليات")).toHaveValue("Card sale");
});
