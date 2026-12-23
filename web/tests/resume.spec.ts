import { chooseFeature } from "./feature-picker";
import { test, expect } from "@playwright/test";

test("Compare editions and resume a report in the same tab", async ({
  page,
}) => {
  await page.goto("/");
  await page.getByRole("link", { name: "المميزات" }).click();
  await chooseFeature(page, "تعليق الفواتير");
  const features = page.locator("#features");
  await expect(
    features.getByRole("button", { name: "جرّب التعليق" }),
  ).toBeVisible();
  await expect(features.getByText(/علّق لحد ٣٠ فاتورة/)).toBeVisible();
  await features
    .getByRole("button", { name: "الديسكتوب", exact: true })
    .click();
  await expect(features.getByText(/علّق فاتورة وارجع لها/)).toBeVisible();
  await features.getByRole("button", { name: "الويب", exact: true }).click();
  await chooseFeature(page, "البيع والباركود");
  await expect(page.locator('a[href*="/StoreSystem"]')).toHaveCount(0);
  await page.getByRole("button", { name: "افتح الكاشير" }).click();
  await page.getByRole("button", { name: "لوحة التحكم", exact: true }).click();
  const period = page.getByLabel("فترة التقرير");
  await period.selectOption("1");
  await page.reload();
  await expect(period).toHaveValue("1");
  await page.getByText("الرئيسية").click();
  await page.reload();
  await expect(page.getByRole("link", { name: "المميزات" })).toBeVisible();
});

test("Only resume a cart for the same demo revision", async ({ page }) => {
  await page.goto("/");
  await page.getByRole("button", { name: "افتح الكاشير" }).click();
  const search = page.getByLabel("بحث", { exact: true });
  await search.fill("QA-0001");
  await page.getByRole("button", { name: /QA-0001/ }).click();
  const checkout = page.getByRole("button", { name: "إتمام البيع النقدي" });
  await expect(checkout).toBeEnabled();
  await page.reload();
  await expect(search).toHaveValue("QA-0001");
  await expect(checkout).toBeEnabled();
  await page.context().clearCookies();
  await page.reload();
  await expect(page.locator(".warn")).toBeVisible();
  await expect(checkout).toBeDisabled();
});
