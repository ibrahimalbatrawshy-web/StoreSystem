import { chooseFeature } from "./feature-picker";
import { test, expect } from "@playwright/test";
test("mobile count keeps draft, reviews discrepancies, confirms once and updates POS", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  await chooseFeature(page, "الأصناف والأسعار");
  await button("إدارة الأصناف").click();
  await button("جرد المخزون").click();
  const lookup = page.getByLabel("بحث الجرد");
  await lookup.fill("2900000000018");
  await lookup.press("Enter");
  const first = page.getByLabel("الكمية الفعلية QA-0001");
  await first.fill("156");
  await lookup.fill("QA-0002");
  await page.getByRole("button", { name: /QA-0002/ }).click();
  await page.getByLabel("الكمية الفعلية QA-0002").fill("175");
  await page.getByLabel("سبب الجرد").fill("جرد الوردية");
  await page.reload();
  await expect(first).toHaveValue("156");
  await expect(page.getByText("عجز 2", { exact: true })).toBeVisible();
  await expect(page.getByText("زيادة 3", { exact: true })).toBeVisible();
  await button("مراجعة واعتماد الجرد").click();
  await button("إلغاء").click();
  await expect(first).toHaveValue("156");
  await button("مراجعة واعتماد الجرد").click();
  await button("تأكيد الجرد").click();
  await expect(page.getByRole("status")).toContainText("تم اعتماد الجرد");
  await page.getByText(/جرد #1/).click();
  await expect(page.getByText(/من 158 إلى 156/)).toBeVisible();
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await button("رجوع للمخزون").click();
  await page.getByLabel("بحث في المخزون").fill("QA-0001");
  await expect(page.locator("tbody")).toContainText("156");
  await button("نقطة البيع").click();
  await page.getByLabel("بحث", { exact: true }).fill("QA-0001");
  await expect(page.locator(".item")).toContainText("متاح 156");
});

test("stock count is atomic, session-only and cannot be replayed or posted by cashier", async ({
  request,
}) => {
  const post = (path: string, data?: unknown) =>
    request.post("/api/v1/demo/" + path, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  const start = async () => (await post("start")).json();
  const staff = { manager: "demo-manager-01", cashier: "demo-cashier-02" };
  await post("start");
  await post("staff/setup", staff);
  const initial = await start();
  const row = { sku: "QA-0001", counted: 0 };
  const command = { version: initial.version, reason: "Count", lines: [row] };
  for (const invalid of [
    { reason: "  " },
    { lines: [] },
    { lines: [row, row] },
    ...[-1, 1.5, null, 1000001].map((counted) => ({
      lines: [row, { sku: "QA-0002", counted }],
    })),
    { lines: [row, { sku: "missing", counted: 2 }] },
  ])
    expect(
      (await post("stock-counts", { ...command, ...invalid })).status(),
    ).toBe(400);
  expect(await start()).toEqual(initial);
  const next = await (await post("stock-counts", command)).json();
  expect(next.items[0].stock).toBe(0);
  expect(next.items.slice(1)).toEqual(initial.items.slice(1));
  expect(next.stockCounts[0].lines[0]).toMatchObject({
    before: 158,
    counted: 0,
  });
  for (const key of ["sales", "shifts", "purchases", "accounts", "invoices"])
    expect(next[key]).toEqual(initial[key]);
  expect((await post("stock-counts", command)).status()).toBe(409);
  await post("staff/logout");
  const view = await (
    await post("staff/login", { role: "cashier", password: staff.cashier })
  ).json();
  expect(view.stockCounts).toEqual([]);
  expect(
    (
      await post("stock-counts", { ...command, version: view.version })
    ).status(),
  ).toBe(403);
});
