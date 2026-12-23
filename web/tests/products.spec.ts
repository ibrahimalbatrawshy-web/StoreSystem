import { chooseFeature } from "./feature-picker";
import { expect, test } from "@playwright/test";

test("Mobile catalog creation, duplicate barcode, edit, archive, restore and sale", async ({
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
  await page.getByLabel("الباركود").fill("2900000000018");
  await page.getByLabel("سعر البيع بالجنيه").fill("20.5");
  await page.getByLabel("الرصيد الافتتاحي").fill("6");
  await button("حفظ الصنف").click();
  await expect(page.locator("form").getByRole("alert")).toContainText(
    "الباركود مستخدم",
  );
  await page.getByLabel("الباركود").fill("000123456789");
  await button("حفظ الصنف").click();
  await button("تعديل").click();
  await page.getByLabel("سعر البيع بالجنيه").fill("21.25");
  await button("حفظ التعديلات").click();
  await expect(page.locator("tbody")).toContainText("21.25");
  await button("أرشفة").click();
  await button("أرشفة الصنف").click();
  await expect(page.locator("tbody tr")).toHaveCount(0);
  await button("الأصناف المؤرشفة").click();
  await button("استعادة").click();
  await expect(button("تعديل")).toBeVisible();
  await page.reload();
  await expect(page.locator("tbody")).toContainText("قهوة البن");
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await button("نقطة البيع").click();
  await page.getByLabel("بحث", { exact: true }).fill("000123456789");
  await page.locator(".item").click();
  await button("إتمام البيع النقدي").click();
  await expect(page.getByText("متاح 5 قطعة")).toBeVisible();
});

test("Reject invalid changes, preserve invoice values and isolate sessions", async ({
  request,
  browser,
}) => {
  const headers = { "X-Store-Demo": "1" };
  const post = (path: string, data: object = {}) =>
    request.post("/api/v1/demo/" + path, { headers, data });
  const { version, items } = await (await post("start")).json();
  const { sku, name, category, barcode } = items[0];
  const edit = { operation: "edit", sku, name, category, barcode, price: 55 };
  for (const invalid of [
    { price: 0 },
    { barcode: items[1].barcode },
    { openingStock: 500 },
    { price: 2.345 },
  ])
    expect(
      (await post("products", { version, ...edit, ...invalid })).status(),
    ).toBe(400);
  const lines = [{ sku, quantity: 1 }];
  const sold = await (await post("sales", { version, lines })).json();
  expect((await post("products", { version, ...edit })).status()).toBe(409);
  const changed = await (
    await post("products", { version: sold.version, ...edit })
  ).json();
  expect(changed.items[0].price).toBe(55);
  expect(changed.invoices[0].lines[0].price).toBe(items[0].price);
  const archived = await (
    await post("products", {
      version: changed.version,
      operation: "archive",
      sku,
    })
  ).json();
  expect(
    (await post("sales", { version: archived.version, lines })).status(),
  ).toBe(409);
  const refunded = await (
    await post("returns", {
      version: archived.version,
      number: 1,
      lines,
      restock: true,
    })
  ).json();
  expect(refunded.sales).toBe(0);
  expect(refunded.items[0].stock).toBe(items[0].stock);
  const other = await browser.newContext();
  try {
    const fresh = await (
      await other.request.post("/api/v1/demo/start", { headers })
    ).json();
    expect(fresh.items[0]).toEqual(items[0]);
  } finally {
    await other.close();
  }
});
