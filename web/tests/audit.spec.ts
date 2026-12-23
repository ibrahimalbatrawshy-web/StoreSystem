import { test, expect } from "@playwright/test";

test("mobile audit finds a sale by SKU and filters its actor and category", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  await button("جرّب الديمو").click();
  await page.getByLabel("بحث", { exact: true }).fill("QA-0001");
  await page.getByRole("button", { name: /QA-0001/ }).click();
  await button("إتمام البيع النقدي").click();
  await expect(page.getByRole("status")).toContainText("11.11");
  await button("سجل العمليات").click();
  const row = page.locator(".audit-log li");
  await expect(row).toContainText("بيع نقدي");
  await page.getByLabel("بحث في سجل العمليات").fill("QA-0001");
  await page.getByLabel("نوع العملية").selectOption("sales");
  await page.getByLabel("منفذ العملية").selectOption("demo");
  await row.locator("summary").click();
  await expect(row.getByText(/QA-0001/)).toBeVisible();
  await page.getByLabel("منفذ العملية").selectOption("cashier");
  await button("مسح الفلاتر").click();
  await expect(row).toHaveCount(1);
  await page.reload();
  await expect(row).toContainText("فاتورة #1");
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
});

test("audit uses server roles and committed mutations, excludes credentials and is private to the session", async ({
  request,
  playwright,
}) => {
  const post = (path: string, data?: object) =>
    request.post("/api/v1/demo/" + path, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  const audit = async () => (await post("audit")).json();
  let state = await (await post("start")).json();
  const act = async (path: string, payload: object) => {
    const res = await post(path, { version: state.version, ...payload });
    expect(res.status()).toBe(200);
    state = await res.json();
  };
  expect((await audit()).entries).toEqual([]);
  const lines = [{ sku: "QA-0001", quantity: 1 }];
  await act("accounts", { action: "create", name: "Office", kind: "company" });
  await act("accounts", { accountId: 1, action: "setLimit", creditLimit: 20 });
  await act("sales", { lines, accountId: 1, paid: 2 });
  await act("accounts", {
    action: "payment",
    accountId: 1,
    amount: 3,
    reference: "#1",
  });
  await act("returns", { number: 1, lines, restock: true });
  await act("accounts", {
    action: "create",
    name: "Supplier",
    kind: "supplier",
  });
  await act("purchases", {
    supplierId: 2,
    reference: "B1",
    lines: [{ ...lines[0], cost: 8 }],
  });
  await act("cash", { cashAction: "expense", amount: 2, note: "Transport" });
  await act("stock-counts", {
    lines: [{ sku: "QA-0001", counted: 150 }],
    reason: "Shelf count",
  });
  await act("products", {
    operation: "edit",
    sku: "QA-0001",
    name: "Updated",
    category: "Food",
    barcode: "2900000000018",
    price: 15,
  });
  const log = await audit();
  expect(log.total).toBe(10);
  expect(log.entries[0].details[0]).toContain("11.11");
  expect(log.entries[1].details[0]).toContain("159");
  expect(log.entries[5].summary).toContain("6.11");
  expect(log.entries[5].summary).toContain("5.00");
  expect(
    (
      await post("sales", {
        lines,
        accountId: 1,
        version: state.version,
        paid: 100,
      })
    ).status(),
  ).toBe(409);
  expect(await audit()).toEqual(log);
  const staff = { manager: "demo-manager-01", cashier: "demo-cashier-02" };
  await act("staff/setup", staff);
  await post("staff/logout");
  expect((await post("audit")).status()).toBe(401);
  await act("staff/login", { role: "cashier", password: staff.cashier });
  expect((await post("audit")).status()).toBe(403);
  const version = state.version;
  await act("sales", { lines, actor: "manager" });
  expect(state.entries).toBeUndefined();
  expect((await post("sales", { version, lines })).status()).toBe(409);
  await post("staff/logout");
  await act("staff/login", { role: "manager", password: staff.manager });
  const final = await audit();
  expect(final.entries[2]).toMatchObject({
    actor: "cashier",
    category: "sales",
  });
  expect(final.total).toBe(17);
  for (const password of Object.values(staff))
    expect(JSON.stringify(final)).not.toContain(password);
  const other = await playwright.request.newContext({
    baseURL: test.info().project.use.baseURL,
    extraHTTPHeaders: { "X-Store-Demo": "1" },
  });
  try {
    await other.post("/api/v1/demo/start");
    expect((await (await other.post("/api/v1/demo/audit")).json()).total).toBe(
      0,
    );
  } finally {
    await other.dispose();
  }
  await post("reset");
  expect((await audit()).entries).toHaveLength(1);
});
