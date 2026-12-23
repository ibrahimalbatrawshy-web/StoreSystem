import { test, expect } from "@playwright/test";
const staff = { manager: "demo-manager-01", cashier: "demo-cashier-02" };

test("shared terminal switches staff, prints cash receipts and locks other tabs", async ({
  page,
  context,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  await button("جرّب الديمو").click();
  await button("إعداد الحسابات").click();
  await page.getByLabel("كلمة مرور المدير").fill(staff.manager);
  await page.getByLabel("كلمة مرور الكاشير").fill(staff.cashier);
  await button("تفعيل الحسابات والدخول كمدير").click();
  await button("مدير · تسجيل الخروج").waitFor();
  const second = await context.newPage();
  await second.goto("/");
  await second.getByText("جرّب الديمو").click();
  await expect(second.getByText("600 صنف")).toBeVisible();
  await page.bringToFront();
  await button("مدير · تسجيل الخروج").click();
  await button("تأكيد الخروج").click();
  await expect(second.getByText("جرّب الديمو")).toBeVisible();
  await second.close();
  await button("الكاشير").click();
  await page.getByLabel("كلمة المرور").fill(staff.cashier);
  await button("دخول").click();
  await expect(page.locator("nav button")).toHaveCount(2);
  await expect(button("آجل")).toHaveCount(0);
  await expect(button("ابدأ من جديد")).toHaveCount(0);
  await page.getByLabel("بحث", { exact: true }).fill("QA-0001");
  await page.locator(".item").first().click();
  await button("إتمام البيع النقدي").click();
  await button("عرض الفاتورة").click();
  await expect(button("طباعة")).toBeVisible();
  await expect(page.getByText("كمية الإرجاع")).toHaveCount(0);
  await page.reload();
  await expect(button("طباعة")).toBeVisible();
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await button("كاشير · تسجيل الخروج").click();
  await button("تأكيد الخروج").click();
  await page.getByLabel("كلمة المرور").fill(staff.manager);
  await button("دخول").click();
  await button("الفواتير").click();
  await expect(page.getByText("كمية الإرجاع")).toBeVisible();
});

test("cashier API projection and permission checks", async ({ request }) => {
  const post = (path: string, data?: object) =>
    request.post("/api/v1/demo/" + path, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  const start = await (await post("start")).json();
  const lines = [{ sku: "QA-0001", quantity: 1 }];
  const customer = await (
    await post("accounts", {
      action: "create",
      kind: "customer",
      name: "Private",
      version: start.version,
    })
  ).json();
  const stock = await (
    await post("products", {
      operation: "create",
      name: "Test",
      barcode: "000010101",
      category: "Test",
      price: 10,
      openingCost: 7,
      unit: "PCS",
      openingStock: 10,
      version: customer.version,
    })
  ).json();
  await post("sales", { version: stock.version, lines });
  expect(
    (await post("staff/setup", { ...staff, cashier: staff.manager })).status(),
  ).toBe(400);
  expect((await post("staff/setup", staff)).status()).toBe(200);
  expect((await post("staff/logout")).status()).toBe(204);
  expect((await post("start")).status()).toBe(401);
  expect(
    (
      await post("staff/login", { role: "manager", password: staff.cashier })
    ).status(),
  ).toBe(401);
  const view = await (
    await post("staff/login", { role: "cashier", password: staff.cashier })
  ).json();
  expect(view.role).toBe("cashier");
  expect(view.invoices).toEqual([]);
  expect(view.accounts).toEqual([]);
  expect(view.items[0].openingCost).toBeNull();
  const version = view.version;
  expect(
    (
      await post("accounts", {
        version,
        action: "setLimit",
        accountId: 1,
        creditLimit: 100,
      })
    ).status(),
  ).toBe(403);
  for (const [route, payload] of Object.entries({
    "staff/setup": staff,
    reset: {},
    cash: { cashAction: "close", amount: 0 },
    accounts: { action: "create", kind: "customer", name: "Another" },
    purchases: { supplierId: 1, reference: "new", lines: [] },
    products: { operation: "archive", sku: "QA-0001" },
    returns: { number: 1, lines, restock: true },
    sales: { lines, accountId: 1 },
  }))
    expect((await post(route, { ...payload, version })).status()).toBe(403);
  const sale = await (
    await post("sales", {
      version,
      lines: [{ sku: stock.items[0].sku, quantity: 1 }],
    })
  ).json();
  expect(sale.invoices).toHaveLength(1);
  expect(sale.invoices[0].lines[0].unitCost).toBeNull();
  expect(sale.shifts).toEqual([]);
  expect(sale.sales).toBe(10);
  await post("staff/logout");
  const manager = await (
    await post("staff/login", { role: "manager", password: staff.manager })
  ).json();
  expect(manager.invoices).toHaveLength(2);
  expect(manager.invoices[1].lines[0].unitCost).toBe(7);
  expect(manager.accounts[0].name).toBe("Private");
});
