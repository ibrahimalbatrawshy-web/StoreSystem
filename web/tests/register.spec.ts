import { test, expect } from "@playwright/test";

test("Cairo, monthly analytics and current stock on mobile", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  await page.evaluate(() => document.fonts.ready);
  expect(
    await page.evaluate(() =>
      Array.from(document.fonts).some(
        (f) => f.family.includes("Cairo") && f.status === "loaded",
      ),
    ),
  ).toBe(true);
  await page.getByText("استكشف لوحة التحكم").click();
  await expect(page.getByText("216", { exact: true })).toBeVisible();
  await page.getByRole("button", { name: /فبراير/ }).click();
  await expect(page.getByText("20,564.63 ج.م", { exact: true })).toBeVisible();
  await expect(page.getByLabel("فترة التقرير")).toHaveValue("1");
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await page.getByRole("button", { name: /مخزون الجلسة الحالية/ }).click();
  await expect(page.getByText("30 صنف", { exact: true })).toBeVisible();
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await page.getByRole("button", { name: "نقطة البيع" }).click();
  await expect(page.getByText("600 صنف")).toBeVisible();
});

test("Arabic checkout, private stock and reset", async ({ page, browser }) => {
  await page.goto("/");
  await page.getByText("جرّب الديمو").click();
  await expect(page.getByText("600 صنف")).toBeVisible();
  const input = page.getByRole("textbox");
  await input.fill("2900000000018");
  await page.getByRole("button", { name: /QA-0001/ }).click();
  await page.getByLabel("زيادة").click();
  await page.getByText("إتمام البيع النقدي").click();
  await expect(page.getByRole("status")).toContainText("22.22");
  await expect(page.getByText("متاح 156 قطعة")).toBeVisible();
  const other = await browser.newPage({
    viewport: { width: 375, height: 800 },
  });
  await other.goto(page.url());
  await other.getByText("جرّب الديمو").click();
  await other.getByRole("textbox").fill("qa-0001");
  await expect(other.getByText("متاح 158 قطعة")).toBeVisible();
  expect(
    await other.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await other.close();
  await page.getByText("ابدأ من جديد").click();
  await expect(page.getByRole("dialog")).toContainText("تبدأ تجربة جديدة");
  await page.getByRole("button", { name: "مسح الجلسة والبدء" }).click();
  await expect(page.getByText("600 صنف")).toBeVisible();
  await input.fill("سكر 500 جم");
  await expect(page.getByText("متاح 158 قطعة").first()).toBeVisible();
});

test("reject duplicate, stale and overstock sales", async ({ request }) => {
  const headers = { "X-Store-Demo": "1" };
  const api = "/api/v1/demo/";
  const start = async () =>
    (await request.post(api + "start", { headers })).json();
  const { version } = await start();
  const sell = (quantity: number) =>
    request.post(api + "sales", {
      headers,
      data: { version, lines: [{ sku: "QA-0001", quantity }] },
    });
  expect((await sell(9999)).status()).toBe(409);
  const responses = await Promise.all([sell(1), sell(1)]);
  expect(responses.map((r) => r.status()).sort()).toEqual([200, 409]);
  expect((await start()).receipts).toBe(1);
});
