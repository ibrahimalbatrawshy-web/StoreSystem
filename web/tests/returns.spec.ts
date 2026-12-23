import { test, expect } from "@playwright/test";
test("partial refund, damaged unit, print and session history", async ({
  page,
}) => {
  await page.goto("/");
  await page.getByText("جرّب الديمو").click();
  await page.getByRole("textbox").fill("QA-0001");
  await page.getByRole("button", { name: /QA-0001/ }).click();
  await page.getByLabel("زيادة").click();
  await page.getByText("إتمام البيع النقدي").click();
  await page.getByText("عرض الفاتورة").click();
  await page.setViewportSize({ width: 375, height: 812 });
  await page.getByRole("button", { name: /زيادة إرجاع/ }).click();
  await page.getByRole("button", { name: /رد 11/ }).click();
  await expect(page.getByRole("dialog")).toContainText("وإعادة الكمية");
  await page.getByRole("button", { name: "تأكيد المرتجع" }).click();
  await expect(page.getByRole("status")).toContainText("وإعادة الكمية");
  await expect(page.locator(".summary")).toContainText("11.11");
  await page.getByText("الكل", { exact: true }).click();
  await page.getByLabel("حالة المرتجع").selectOption("bad");
  await page.getByRole("button", { name: /رد 11/ }).click();
  await expect(page.getByRole("dialog")).toContainText("دون إعادة الكمية");
  await page.getByRole("button", { name: "تأكيد المرتجع" }).click();
  await expect(page.getByRole("status")).toContainText("دون تغيير");
  await expect(page.locator(".summary")).toContainText("0.00");
  await expect(page.getByText("مرتجع كامل")).toBeVisible();
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await page.emulateMedia({ media: "print" });
  await expect(page.locator("nav")).toBeHidden();
  await expect(page.locator(".ticket")).toBeVisible();
  await page.emulateMedia({ media: "screen" });
  await page.getByRole("button", { name: "نقطة البيع" }).click();
  await expect(page.getByText("متاح 157 قطعة")).toBeVisible();
  await page.reload();
  await expect(
    page.getByRole("heading", { name: "نقطة البيع", exact: true }),
  ).toBeVisible();
  await page.getByRole("button", { name: "الفواتير" }).click();
  await expect(page.getByText("مرتجع كامل")).toBeVisible();
});
test("invalid refund is atomic and cannot be replayed", async ({ request }) => {
  const post = (path: string, data?: unknown) =>
    request.post("/api/v1/demo/" + path, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  const start = await (await post("start")).json();
  const line = { sku: "QA-0001", quantity: 1 };
  const sale = await (
    await post("sales", { version: start.version, lines: [line] })
  ).json();
  const refund = {
    number: 1,
    version: sale.version,
    restock: true,
    lines: [line],
  };
  for (const extra of [line, { sku: "QA-0002", quantity: 1 }])
    expect(
      (await post("returns", { ...refund, lines: [line, extra] })).status(),
    ).toBe(409);
  expect(
    (
      await post("returns", { ...refund, lines: [{ ...line, quantity: 2 }] })
    ).status(),
  ).toBe(409);
  const success = await (await post("returns", refund)).json();
  expect(success.sales).toBe(0);
  expect(success.items[0].stock).toBe(start.items[0].stock);
  expect((await post("returns", refund)).status()).toBe(409);
  expect(
    (await post("returns", { ...refund, version: success.version })).status(),
  ).toBe(409);
});
