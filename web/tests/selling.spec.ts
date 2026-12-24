import { chooseFeature } from "./feature-picker";
import { test, expect } from "@playwright/test";
test("volume price, separate discount, barcode conflicts, cash-first mixed returns", async ({
  request,
}) => {
  let state!: import("../src/app/page").Snapshot;
  async function act(path: string, data: object = {}, ok = true) {
    const resp = await request.post("/api/v1/demo/" + path, {
      headers: { "X-Store-Demo": "1" },
      data: { ...data, version: state?.version },
    });
    expect(resp.status(), path).toBe(ok ? 200 : path === "sales" ? 409 : 400);
    if (ok) state = await resp.json();
  }
  await act("start");
  const item = {
    operation: "create",
    name: "Tea",
    category: "Drinks",
    barcode: "897654321",
    aliases: ["01234567"],
    unit: "PCS",
    openingStock: 20,
    price: 20,
    plan: { wholesale: 15, minimum: 3, discount: 10 },
  };
  await act("products", item);
  const sku = state.items[0].sku;
  await act("products", { ...item, barcode: "8907123456" }, false);
  await act("sales", { lines: [{ sku, quantity: 1 }], card: true });
  expect(state.invoices.at(-1)!.total).toBe(18);
  const order = { lines: [{ sku, quantity: 3 }], card: true, cardPart: 30 };
  await act("sales", { ...order, cardPart: 45 }, false);
  await act("sales", { ...order, expectedTotal: 54 }, false);
  await act("sales", order);
  expect(state.invoices.at(-1)!.total).toBe(45);
  expect(state.shifts[0].expected).toBe(1015);
  for (const quantity of [1, 2]) {
    await act("returns", {
      number: 2,
      restock: true,
      lines: [{ sku, quantity }],
    });
    expect(state.shifts[0].expected).toBe(1000);
  }
  expect(state.items[0].stock).toBe(19);
});

test("mobile user can set an offer, sell by alternate barcode and split the payment", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  await chooseFeature(page, "الأصناف والأسعار");
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  await page.getByRole("button", { name: "إدارة الأصناف" }).click();
  await button("إضافة صنف").click();
  await page.getByLabel("اسم الصنف").fill("شاي العرض");
  await page.getByLabel("الفئة").fill("مشروبات");
  await page.getByLabel("الباركود", { exact: true }).fill("702211334455");
  await page.getByLabel("سعر البيع بالجنيه").fill("20");
  await page.getByLabel("الرصيد الافتتاحي").fill("6");
  await page.locator(".selling-options summary").click();
  await page.getByLabel("سعر الجملة للوحدة").fill("15");
  await page.getByLabel("خصم القطاعي").fill("10");
  await page.getByLabel("باركودات إضافية").fill("000123456789, 909090909");
  await button("حفظ الصنف").click();
  await expect(button("تعديل")).toBeVisible();
  await button("نقطة البيع").click();
  await page.getByLabel("بحث", { exact: true }).fill("000123456789");
  const tile = page.locator(".item");
  await expect(tile).toContainText("18.00");
  await tile.click();
  await tile.click();
  await button("بطاقة").click();
  await page.getByLabel("تقسيم بين نقدي وبطاقة").check();
  await page.getByLabel("مبلغ البطاقة").fill("20");
  await expect(page.locator(".split-sale")).toContainText("10.00");
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await button("تسجيل الدفع المختلط").click();
  await button("تأكيد تسجيل الدفع").click();
  await expect(page.getByRole("status")).toContainText("30.00");
});
