import { chooseFeature } from "./feature-picker";
import { test, expect } from "@playwright/test";

test("mobile shift: open, deposit, expense, reconcile and reopen", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 850 });
  await page.goto("/");
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  await chooseFeature(page, "الورديات والمصروفات");
  await button("جرّب الخزينة").click();
  await page.getByLabel("رصيد البداية").fill("500");
  await button("فتح الوردية").click();
  const balance = page.locator(".cash-overview strong").first();
  await expect(balance).toContainText("500.00");
  await page.getByLabel("نوع الحركة").selectOption("deposit");
  await page.getByLabel("الوصف").fill("تغذية الدرج");
  await page.getByLabel("المبلغ").fill("100");
  await button("تسجيل إيداع").click();
  await button("تأكيد الإيداع").click();
  await expect(balance).toContainText("600.00");
  await page.getByLabel("نوع الحركة").selectOption("expense");
  await page.getByLabel("الوصف").fill("مصاريف توصيل");
  await page.getByLabel("المبلغ").fill("601");
  await expect(button("تسجيل مصروف")).toBeDisabled();
  await page.getByLabel("المبلغ").fill("12.25");
  await button("تسجيل مصروف").click();
  await button("تأكيد المصروف").click();
  await expect(balance).toContainText("587.75");
  await page.reload();
  await expect(page.locator(".cash-log")).toContainText("مصاريف توصيل");
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await page.getByLabel("الرصيد الفعلي").fill("585");
  await expect(page.locator("output")).toContainText("عجز 2.75");
  await button("إقفال الوردية").click();
  await button("إلغاء").click();
  await expect(balance).toContainText("587.75");
  await button("إقفال الوردية").click();
  await button("تأكيد الإقفال").click();
  await expect(page.locator(".cash-desk summary")).toContainText("عجز 2.75");
  await page.getByLabel("رصيد البداية").fill("585");
  await button("فتح الوردية").click();
  await expect(balance).toContainText("585.00");
  await expect(page.locator(".cash-overview")).toContainText("وردية رقم 2");
});

test("cash reconciliation across credit, purchases, refunds, stale and closed shifts", async ({
  request,
}) => {
  const post = (route: string, data?: object) =>
    request.post("/api/v1/demo/" + route, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  let snapshot = await (await post("start")).json();
  const act = async (route: string, body: object, status = 200) => {
    const result = await post(route, { ...body, version: snapshot.version });
    expect(result.status()).toBe(status);
    if (status === 200) snapshot = await result.json();
  };
  const line = { sku: "QA-0001", quantity: 1 };
  const lines = [line];
  await act("accounts", {
    action: "create",
    kind: "customer",
    name: "Customer",
  });
  await act("accounts", {
    action: "create",
    kind: "supplier",
    name: "Supplier",
  });
  await act("sales", { accountId: 1, lines });
  expect(snapshot.shifts).toEqual([]);
  await act("returns", { number: 1, lines, restock: true });
  expect(snapshot.shifts).toEqual([]);
  await act("sales", { accountId: 1, paid: 2, lines });
  expect(snapshot.shifts[0].expected).toBe(1002);
  await act("accounts", {
    action: "payment",
    accountId: 1,
    reference: "#2",
    amount: 3,
  });
  await act("returns", { number: 2, lines, restock: true });
  expect(
    snapshot.shifts[0].movements.map((m: { amount: number }) => m.amount),
  ).toEqual([2, 3, -5]);
  await act("sales", { lines });
  const purchase = {
    supplierId: 2,
    reference: "B1",
    lines: [{ ...line, cost: 2000 }],
    paid: 1500,
  };
  await act("purchases", purchase, 422);
  expect((await (await post("start")).json()).version).toBe(snapshot.version);
  await act("purchases", { ...purchase, paid: 100 });
  await act("accounts", {
    action: "payment",
    accountId: 2,
    reference: "B1",
    amount: 50,
  });
  expect(snapshot.shifts[0].expected).toBe(861.11);
  expect(snapshot.accounts[1].balance).toBe(1850);
  await act("cash", { cashAction: "open", amount: 0 }, 400);
  await act(
    "cash",
    { cashAction: "expense", amount: 900, note: "delivery" },
    422,
  );
  await act(
    "cash",
    { cashAction: "expense", amount: 1.001, note: "delivery" },
    400,
  );
  const close = { version: snapshot.version, cashAction: "close", amount: 862 };
  const attempts = await Promise.all([
    post("cash", close),
    post("cash", close),
  ]);
  expect(attempts.map((r) => r.status()).sort()).toEqual([200, 409]);
  snapshot = await (await post("start")).json();
  expect(snapshot.shifts[0].difference).toBe(0.89);
  const first = snapshot.shifts[0];
  await act("sales", { lines }, 422);
  await act("returns", { number: 3, lines, restock: true }, 422);
  await act(
    "accounts",
    { action: "payment", accountId: 2, reference: "B1", amount: 25 },
    422,
  );
  expect(await (await post("start")).json()).toEqual(snapshot);
  await act("cash", { cashAction: "open", amount: 862 });
  await act("returns", { number: 3, lines, restock: true });
  expect(snapshot.shifts[0]).toEqual(first);
  expect(snapshot.shifts[1].expected).toBe(850.89);
});
