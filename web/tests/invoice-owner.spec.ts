import { chooseFeature } from "./feature-picker";
import { test, expect } from "@playwright/test";

test("start credit from invoices, require a buyer, and retain the name in print", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  await chooseFeature(page, "الفواتير والمرتجعات");
  await page.getByText("افتح الفواتير").click();
  await page.getByRole("button", { name: "فاتورة آجل" }).click();
  await page.getByLabel("بحث", { exact: true }).fill("QA-0001");
  await page.getByRole("button", { name: /QA-0001/ }).click();
  await page.getByText(/عرض السلة/).click();
  const finish = page.getByRole("button", { name: "إتمام البيع الآجل" });
  await expect(finish).toBeDisabled();
  await page.getByLabel("نوع الحساب الجديد").selectOption("company");
  await page.getByLabel("اسم العميل أو الشركة").fill("النور");
  await page.getByText("إضافة واختيار الحساب").click();
  await expect(finish).toBeEnabled();
  await page.getByLabel("مدفوع الآن").fill("1");
  await finish.click();
  await page.getByText("عرض الفاتورة").click();
  await page.getByLabel("تصفية الفواتير").selectOption("due");
  await page.getByLabel("بحث الفواتير").fill("النور");
  await expect(page.locator(".invoice-list")).toContainText("شركة • النور");
  await page.emulateMedia({ media: "print" });
  await expect(page.locator(".ticket")).toContainText("آجل • شركة • النور");
  await expect(page.locator(".ticket")).toContainText("10.11");
  await page.emulateMedia({ media: "screen" });
  await page.getByRole("button", { name: "فاتورة نقدي" }).click();
  await expect(
    page.getByRole("button", { name: "نقدي", exact: true }),
  ).toHaveAttribute("aria-pressed", "true");
  await page.getByRole("button", { name: "آجل", exact: true }).click();
  await page.getByLabel("صاحب الفاتورة").selectOption("1");
  await expect(page.getByText(/الرصيد السابق على النور/)).toContainText(
    "10.11",
  );
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
});
