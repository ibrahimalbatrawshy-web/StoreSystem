import { expect, test } from "@playwright/test";

test("credit limit on mobile suggests the minimum advance and restores credit after payment", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  await page.goto("/");
  await page.getByText("جرّب دفتر الآجل").click();
  await page.getByLabel("اسم الحساب").fill("عميل الحد");
  await button("إضافة حساب").click();
  await button("تحديد حد").click();
  await page.getByLabel("الحد الائتماني بالجنيه").fill("10");
  await button("حفظ الحد").click();
  await expect(page.locator(".credit-cap")).toContainText("10.00");
  await button("بيع على الحساب").click();
  await page.getByLabel("بحث", { exact: true }).fill("QA-0001");
  await page.getByRole("button", { name: /QA-0001/ }).click();
  await expect(button("إتمام البيع الآجل")).toBeDisabled();
  await expect(page.getByText(/أقل دفعة مطلوبة/)).toContainText("1.11");
  await button("استخدام أقل دفعة").click();
  await expect(page.getByLabel("مدفوع الآن")).toHaveValue("1.11");
  await button("إتمام البيع الآجل").click();
  await expect(page.getByRole("status")).toContainText("10.00");
  await button("الآجل").click();
  await expect(button("بيع على الحساب")).toBeDisabled();
  await page.getByLabel("مبلغ الدفعة").fill("3.50");
  await button("تحصيل دفعة").click();
  await expect(page.locator(".credit-cap")).toContainText("3.50");
  await expect(button("بيع على الحساب")).toBeEnabled();
  await page.reload();
  await expect(page.locator(".credit-cap")).toContainText("3.50");
  await button("تعديل الحد").click();
  await button("إلغاء الحد").click();
  await expect(page.locator(".credit-cap")).toContainText("بدون حد");
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
});

test("company limit is enforced atomically against previous debt and freed by returns", async ({
  request,
}) => {
  const post = (path: string, data?: unknown) =>
    request.post("/api/v1/demo/" + path, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  const start = async () => (await post("start")).json();
  const account = async (version: string, data: object) =>
    post("accounts", { version, accountId: 1, ...data });
  const created = await (
    await account((await start()).version, {
      action: "create",
      kind: "company",
      name: "Company",
    })
  ).json();
  for (const creditLimit of [null, -1, 1.111, 1000000000])
    expect(
      (
        await account(created.version, { action: "setLimit", creditLimit })
      ).status(),
    ).toBe(400);
  const capped = await (
    await account(created.version, { action: "setLimit", creditLimit: 15 })
  ).json();
  const lines = [{ sku: "QA-0001", quantity: 1 }];
  const sell = (version: string, paid = 0) =>
    post("sales", { version, lines, accountId: 1, paid });
  const first = await (await sell(capped.version)).json();
  const rejected = await sell(first.version, 7.21);
  expect(rejected.status()).toBe(422);
  expect(await rejected.json()).toEqual({ code: "credit_limit" });
  expect(await start()).toEqual(first);
  const atLimit = await (await sell(first.version, 7.22)).json();
  expect(atLimit.accounts[0].balance).toBe(15);
  const returned = await (
    await post("returns", {
      version: atLimit.version,
      number: 1,
      lines,
      restock: true,
    })
  ).json();
  expect(returned.accounts[0].balance).toBe(3.89);
  const again = await (await sell(returned.version)).json();
  expect(again.accounts[0].balance).toBe(15);
  const frozen = await (
    await account(again.version, { action: "setLimit", creditLimit: 0 })
  ).json();
  expect(frozen.accounts[0].balance).toBe(15);
  expect(frozen.accounts[0].limitChanges).toHaveLength(2);
  expect((await sell(frozen.version, 11.1)).status()).toBe(422);
  const supplier = await (
    await account(frozen.version, {
      action: "create",
      kind: "supplier",
      name: "Supplier",
    })
  ).json();
  expect(
    (
      await account(supplier.version, {
        accountId: 2,
        action: "setLimit",
        creditLimit: 5,
      })
    ).status(),
  ).toBe(400);
});
