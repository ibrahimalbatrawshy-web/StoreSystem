import { chooseFeature } from "./feature-picker";
import { expect, test } from "@playwright/test";

test("Sell a quarter kilo and reconcile remaining weight", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  await chooseFeature(page, "الأصناف والأسعار");
  await page.getByRole("button", { name: "إدارة الأصناف" }).click();
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  await button("إضافة صنف").click();
  await page.getByLabel("اسم الصنف").fill("قهوة البن");
  await page.getByLabel("الفئة").fill("مشروبات");
  await page.getByLabel("الباركود").fill("000123456789");
  await page.getByLabel("سعر البيع بالجنيه").fill("19.98");

  await page.getByLabel("وحدة البيع").selectOption("KG");
  await page.getByLabel("الرصيد الافتتاحي").fill("0.75");
  await button("حفظ الصنف").click();
  await button("نقطة البيع").click();
  await page.getByLabel("بحث", { exact: true }).fill("000123456789");
  await page.locator(".item").click();
  const weight = page.getByLabel(/الوزن بالكيلو/);
  await weight.fill("");
  await weight.pressSequentially("0.25");
  await weight.blur();
  await expect(weight).toHaveValue("0.25");
  await expect(page.getByText(/5\.00/).first()).toBeVisible();
  await button("إتمام البيع النقدي").click();
  await expect(page.locator(".item")).toContainText("0.5");
});
