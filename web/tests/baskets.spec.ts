import { test, expect } from "@playwright/test";

test("hold, resume and refund a card sale without moving cash", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  await page.getByText("جرّب الديمو").click();
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  const state = async () =>
    (
      await page.request.post("/api/v1/demo/start", {
        headers: { "X-Store-Demo": "1" },
      })
    ).json();
  await page.getByRole("textbox").fill("QA-0001");
  await page.getByRole("button", { name: /QA-0001/ }).click();
  await button("بطاقة").click();
  await button("تعليق الفاتورة").click();
  await expect(page.getByText("الفواتير المعلقة (1)")).toBeVisible();
  const held = await state();
  expect(held.invoices).toHaveLength(0);
  expect(held.baskets).toHaveLength(1);
  await page.reload();
  await page.getByText("الفواتير المعلقة (1)").click();
  await button("استرجاع").click();
  await expect(button("بطاقة")).toHaveAttribute("aria-pressed", "true");
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await button("تسجيل البيع بالبطاقة").click();
  await button("تأكيد تسجيل الدفع").click();
  await page.getByText("عرض الفاتورة").click();
  const sold = await state();
  expect(sold.baskets).toHaveLength(0);
  expect(sold.invoices[0].card).toBe(true);
  expect(sold.shifts).toEqual(held.shifts);
  await page.getByRole("button", { name: /زيادة إرجاع/ }).click();
  await page.getByRole("button", { name: /رد 11/ }).click();
  await expect(page.getByRole("dialog")).toContainText("جهاز الدفع الخارجي");
  await button("تأكيد المرتجع").click();
  await expect(page.getByRole("status")).toContainText("للبطاقة");
  const returned = await state();
  expect(returned.shifts).toEqual(held.shifts);
  expect(returned.sales).toBe(0);
  expect(returned.items).toEqual(held.items);
});

test("stock changes block resuming a held basket, and only the current revision can discard it", async ({
  request,
}) => {
  const post = (path: string, data: object = {}) =>
    request.post("/api/v1/demo/" + path, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  const initial = await (await post("start")).json();
  const { sku, stock } = initial.items[0];
  const lines = [{ sku, quantity: stock }];
  const held = await (
    await post("baskets", {
      basketAction: "hold",
      lines,
      version: initial.version,
    })
  ).json();
  const id = held.baskets[0].id;
  const sold = await (
    await post("sales", { version: held.version, lines })
  ).json();
  expect(
    (
      await post("baskets", {
        version: sold.version,
        basketAction: "resume",
        id,
      })
    ).status(),
  ).toBe(400);
  expect(
    (
      await post("baskets", {
        version: held.version,
        basketAction: "discard",
        id,
      })
    ).status(),
  ).toBe(409);
  const removed = await (
    await post("baskets", {
      version: sold.version,
      basketAction: "discard",
      id,
    })
  ).json();
  expect(removed.baskets).toEqual([]);
  expect(removed.invoices).toEqual(sold.invoices);
  expect(removed.items).toEqual(sold.items);
  expect(removed.shifts).toEqual(sold.shifts);
});
