import { test, expect } from "@playwright/test";

test("credit sale with deposit, collection and split refund", async ({
  page,
}) => {
  await page.goto("/");
  await page.getByText("جرّب دفتر الآجل").click();
  await page.getByLabel("اسم الحساب").fill("عميل اختبار");
  await page.getByRole("button", { name: "إضافة حساب", exact: true }).click();
  await page.getByRole("button", { name: "بيع على الحساب" }).click();
  await page.getByLabel("بحث", { exact: true }).fill("QA-0001");
  await page.getByRole("button", { name: /QA-0001/ }).click();
  await page.getByLabel("مدفوع الآن").fill("2");
  await page.getByText("إتمام البيع الآجل").click();
  await expect(page.getByRole("status")).toContainText("9.11");
  await page.getByRole("button", { name: "الآجل", exact: true }).click();
  await page.getByLabel("مبلغ الدفعة").fill("3");
  await page.getByText("تحصيل دفعة").click();
  await expect(page.locator(".book-totals")).toContainText("6.11");
  await page.getByRole("button", { name: "الفواتير", exact: true }).click();
  await page.getByText("الكل", { exact: true }).click();
  await page.getByRole("button", { name: /خصم 6.11.*5.00/ }).click();
  await expect(page.getByRole("dialog")).toContainText("خصم 6.11");
  await page.getByRole("button", { name: "تأكيد المرتجع" }).click();
  await expect(page.getByRole("status")).toContainText("خصم 6.11");
  await page.getByRole("button", { name: "الآجل", exact: true }).click();
  await expect(page.locator(".book-totals strong").first()).toHaveText(
    "0.00 ج.م",
  );
});

test("supplier payment on mobile", async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  await page.getByText("جرّب دفتر الآجل").click();
  await page.getByLabel("نوع الحساب").selectOption("supplier");
  await page.getByLabel("اسم الحساب").fill("شركة توزيع");
  await page.getByRole("button", { name: "إضافة حساب", exact: true }).click();
  await page.getByLabel("رقم فاتورة المورد").fill("INV-22");
  await page.getByLabel("المبلغ المستحق").fill("500");
  await page.getByLabel("الاستحقاق").fill("2025-01-01");
  await page.getByText("تسجيل مديونية", { exact: true }).click();
  await expect(page.getByText(/متأخر/)).toBeVisible();
  await page.getByLabel("مبلغ الدفعة").fill("100");
  await page.getByText("سداد للمورد").click();
  await expect(page.locator(".book-totals strong").last()).toContainText(
    "400.00",
  );
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
});

test("company balances remain separate, no duplicate or excess collection", async ({
  request,
}) => {
  const post = (route: string, data?: unknown) =>
    request.post("/api/v1/demo/" + route, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  const start = await (await post("start")).json();
  const company = await (
    await post("accounts", {
      action: "create",
      kind: "company",
      name: "Office",
      version: start.version,
    })
  ).json();
  const sale = await (
    await post("sales", {
      accountId: 1,
      version: company.version,
      lines: [{ sku: "QA-0001", quantity: 1 }],
    })
  ).json();
  const payment = {
    accountId: 1,
    version: sale.version,
    action: "payment",
    amount: 11.11,
    reference: "#1",
  };
  for (const amount of [12, -1, 0, 0.001])
    expect((await post("accounts", { ...payment, amount })).status()).toBe(400);
  const result = await (await post("accounts", payment)).json();
  expect(result.accounts[0].balance).toBe(0);
  expect(result.sales).toBe(11.11);
  expect(result.invoices[0].outstanding).toBe(0);
  expect((await post("accounts", payment)).status()).toBe(409);
  expect(
    (await post("accounts", { ...payment, version: result.version })).status(),
  ).toBe(400);
});
