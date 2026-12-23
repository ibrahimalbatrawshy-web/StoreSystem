import { chooseFeature } from "./feature-picker";
import { test, expect } from "@playwright/test";
test("receive multiple products, refresh draft, pay remaining supplier balance on mobile", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  await chooseFeature(page, "استلام المشتريات");
  await button("استلم فاتورة مورد").click();
  await page.getByLabel("اسم المورد").fill("شركة توزيع");
  await button("إضافة المورد").click();
  await expect(page.getByLabel("المورد", { exact: true })).toHaveValue("1");
  await page.getByLabel("رقم فاتورة المورد").fill("R-01");
  for (const sku of ["QA-0001", "QA-0002"]) {
    await page.getByLabel("بحث أصناف الشراء").fill(sku);
    await page.locator(".purchase-match").click();
  }
  await page.getByLabel("الكمية").first().fill("3");
  await page.getByLabel("تكلفة الوحدة").first().fill("8.25");
  await page.getByLabel("تكلفة الوحدة").last().fill("12");
  await page.getByLabel("المدفوع الآن").fill("6.75");
  await page.getByLabel("الاستحقاق").fill("2027-09-09");
  await button("المخزون").click();
  await button("المشتريات").click();
  await expect(page.locator(".purchase-row")).toHaveCount(2);
  await page.reload();
  await expect(page.locator(".book-totals strong").first()).toContainText(
    "36.75",
  );
  await expect(page.locator(".book-totals strong").last()).toContainText(
    "30.00",
  );
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await button("استلام البضاعة").click();
  await button("إلغاء").click();
  await expect(page.locator(".purchase-history")).toHaveCount(0);
  await button("استلام البضاعة").click();
  await button("تأكيد الاستلام").click();
  await expect(page.locator(".purchase-history")).toContainText("30.00");
  await button("المخزون").click();
  await page.getByLabel("بحث في المخزون").fill("QA-0001");
  await expect(page.locator("tbody")).toContainText("161 قطعة");
  await expect(page.locator("tbody")).toContainText("8.25");
  await button("الآجل").click();
  await expect(page.locator(".book-totals strong").last()).toContainText(
    "30.00",
  );
  await page.getByLabel("مبلغ الدفعة").fill("30");
  await button("سداد للمورد").click();
  await expect(page.locator(".book-totals strong").last()).toContainText(
    "0.00",
  );
  await button("المشتريات").click();
  await expect(page.locator(".purchase-history")).toContainText("مسددة");
});

test("purchase validation is atomic and all payments and receipts survive sales", async ({
  request,
}) => {
  const post = (route: string, data: object = {}) =>
    request.post("/api/v1/demo/" + route, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  const start = async () => (await post("start")).json();
  const initial = await start();
  const create = async (version: string, kind: string, name: string) =>
    (await post("accounts", { action: "create", kind, name, version })).json();
  const a = await create(initial.version, "customer", "customer");
  const b = await create(a.version, "supplier", "supplier");
  const line = { sku: "QA-0001", quantity: 2, cost: 7.25 };
  const body = {
    supplierId: 2,
    reference: "A1",
    version: b.version,
    lines: [line],
    paid: 14.5,
  };
  for (const invalid of [
    { supplierId: 1 },
    { paid: 14.51 },
    { lines: [line, line] },
    { lines: [line, { ...line, sku: "QA-0002", cost: -1 }] },
    { lines: [{ ...line, quantity: 0 }] },
    { reference: " " },
  ]) {
    expect((await post("purchases", { ...body, ...invalid })).status()).toBe(
      400,
    );
  }
  expect((await start()).items[0]).toEqual(initial.items[0]);
  const attempts = await Promise.all([
    post("purchases", body),
    post("purchases", body),
  ]);
  expect(attempts.map((a) => a.status()).sort()).toEqual([200, 409]);
  const next = await start();
  expect(next.items[0].stock).toBe(160);
  expect(next.accounts[1].balance).toBe(0);
  expect(next.sales).toBe(0);
  expect(
    (
      await post("purchases", {
        ...body,
        version: next.version,
        reference: " a1 ",
      })
    ).status(),
  ).toBe(400);
  expect(
    (
      await post("accounts", {
        version: next.version,
        action: "debt",
        accountId: 2,
        reference: "A1",
        amount: 14.5,
      })
    ).status(),
  ).toBe(400);
  const lines = [{ sku: line.sku, quantity: 1 }];
  const sale = await (
    await post("sales", { version: next.version, lines })
  ).json();
  const returned = await (
    await post("returns", {
      version: sale.version,
      lines,
      number: 1,
      restock: true,
    })
  ).json();
  expect(returned.purchases).toEqual(next.purchases);
  expect(returned.items[0]).toEqual(next.items[0]);
});
