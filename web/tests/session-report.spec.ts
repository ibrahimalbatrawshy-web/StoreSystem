import { test, expect, type Page } from "@playwright/test";

async function setup(page: Page) {
  let version: string;
  return async (route: string, body: object = {}) => {
    const result = await page.request.post("/api/v1/demo/" + route, {
      headers: { "X-Store-Demo": "1" },
      data: { ...body, version },
    });
    expect(result.status()).toBe(200);
    const snapshot = await result.json();
    version = snapshot.version;
    return snapshot;
  };
}

test("Session profit uses sale-time costs, distinguishes damaged returns and ages balances", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 810 });
  const post = await setup(page);
  await post("start");
  const created = await post("products", {
    operation: "create",
    name: "قهوة",
    category: "مشروبات",
    barcode: "0080808080",
    unit: "PCS",
    openingStock: 6,
    price: 20,
    openingCost: 8,
  });
  const sku = created.items[0].sku;
  await post("sales", { lines: [{ sku, quantity: 5 }] });
  await post("accounts", {
    action: "create",
    name: "مورد القهوة",
    kind: "supplier",
  });
  await post("purchases", {
    supplierId: 1,
    reference: "PO-5",
    paid: 2,
    lines: [{ sku, quantity: 2, cost: 10 }],
    due: "2020-01-01",
  });
  await post("accounts", {
    action: "payment",
    accountId: 1,
    reference: "PO-5",
    amount: 3,
  });
  for (const restock of [true, false])
    await post("returns", {
      number: 1,
      restock,
      lines: [{ sku, quantity: 1 }],
    });
  await post("cash", { cashAction: "expense", note: "توصيل", amount: 5 });
  await page.goto("/");
  await page.getByText("استكشف لوحة التحكم").click();
  const report = page.locator(".live-report");
  await expect(report.locator(".metrics strong").first()).toHaveText(
    "60.00 ج.م",
  );
  await expect(report.locator(".metrics strong").nth(1)).toHaveText(
    "23.00 ج.م",
  );
  await expect(report.locator(".metrics strong").nth(2)).toHaveText(
    "20.00 ج.م",
  );
  await expect(report.locator(".live-product")).toContainText("100.00%");
  await expect(report.locator("summary")).toContainText("15.00");
  await report.locator("summary").click();
  await expect(report.getByText("أكتر من ٦٠ يوم")).toBeVisible();
  await expect(report.getByText("PO-5")).toBeVisible();
  await report.getByText("عرض كل الاقتراحات").click();
  await expect(report.getByText("اطلب 9 قطعة").first()).toBeVisible();
  const [month, year] = new Intl.DateTimeFormat("en-US", {
    timeZone: "Africa/Cairo",
    year: "numeric",
    month: "2-digit",
  })
    .format(new Date())
    .split("/");
  await page.getByLabel("سنة التقرير الفعلي").selectOption(year);
  const period = page.getByLabel("شهر التقرير الفعلي");
  await period.selectOption(month === "01" ? "02" : "01");
  await expect(report.locator(".metrics strong").first()).toHaveText(
    "0.00 ج.م",
  );
  await expect(report.locator(".metrics strong").nth(2)).toHaveText("0.00 ج.م");
  await period.selectOption(month);
  await expect(report.locator(".metrics strong").nth(1)).toHaveText(
    "23.00 ج.م",
  );
  await period.selectOption("");
  await expect(report.locator(".metrics strong").nth(1)).toHaveText(
    "23.00 ج.م",
  );
  await expect(
    report
      .locator(".live-line")
      .filter({ hasText: "قهوة" })
      .filter({ hasText: sku }),
  ).toContainText("90.00");
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await page.getByText("نموذج ٢٠٢٦").click();
  await expect(page.getByLabel("فترة التقرير")).toBeVisible();
  await page.getByText("تقرير الجلسة").click();
  await page.reload();
  await expect(report.locator(".metrics strong").nth(1)).toHaveText(
    "23.00 ج.م",
  );
});

test("unknown cost is never counted as zero, even after a later edit", async ({
  page,
}) => {
  const post = await setup(page);
  const start = await post("start");
  const { sku, name, category, barcode, price } = start.items[0];
  await post("sales", { lines: [{ sku, quantity: 1 }] });
  await post("products", {
    operation: "edit",
    sku,
    name,
    category,
    barcode,
    price,
    openingCost: 8,
  });
  await page.goto("/");
  await page.getByText("استكشف لوحة التحكم").click();
  await expect(page.getByRole("note")).toContainText("11.11");
  await expect(page.locator(".live-report .metrics strong").nth(1)).toHaveText(
    "غير متاح",
  );
  await page.getByRole("button", { name: "نقطة البيع", exact: true }).click();
  await page.getByLabel("بحث", { exact: true }).fill(sku);
  await page.locator(".item").first().click();
  await page.getByText("إتمام البيع النقدي").click();
  await expect(page.getByText("عرض الفاتورة")).toBeVisible();
  await page.getByRole("button", { name: "لوحة التحكم", exact: true }).click();
  await expect(page.locator(".live-report .metrics strong").nth(1)).toHaveText(
    "3.11 ج.م",
  );
  await expect(page.getByRole("note")).toContainText("11.11");
});
