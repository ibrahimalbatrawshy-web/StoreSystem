import { test, expect } from "@playwright/test";
import { chooseFeature } from "./feature-picker";
import type { Snapshot } from "../src/app/page";

test("move a lot, close amounts, preserve included tax after changing rate and deny employee actions", async ({
  request,
}) => {
  let state!: Snapshot;
  async function act(path: string, data: object = {}, status = 200) {
    const r = await request.post("/api/v1/demo/" + path, {
      headers: { "X-Store-Demo": "1" },
      data: { ...data, version: state?.version },
    });
    expect(r.status(), path).toBe(status);
    if (status === 200) state = await r.json();
  }
  await act("start");
  const sku = "QA-0001";
  await act("operations", { control: "warehouse", name: "Back" });
  await act("operations", { control: "profile", name: "Market", rate: 10 });
  await act("accounts", {
    action: "create",
    kind: "supplier",
    name: "Supplier",
  });
  await act("purchases", {
    reference: "TEST",
    supplierId: 1,
    lines: [{ sku, quantity: 3, cost: 10, batch: "B", expiry: "2099-01-01" }],
  });
  const move = { control: "transfer", from: 0, to: 1, sku, quantity: 2 };
  await act("operations", move);
  expect(state.purchases[0].lines[0].remaining).toBe(1);
  await act("operations", { ...move, from: 1, to: 0, quantity: 3 }, 400);
  await act("operations", { ...move, from: 1, to: 0 });
  expect(state.purchases[0].lines[0].remaining).toBe(3);
  await act("sales", { card: true, lines: [{ sku, quantity: 1 }] });
  const bill = state.invoices[0];
  expect(bill.tax).toBe(Math.round((bill.total * 100) / 11) / 100);
  await act("operations", { control: "profile", name: "New", rate: 15 });
  await act("operations", { control: "close" });
  expect(state.operations?.periods[0].tax).toBe(bill.tax);
  expect(state.operations?.periods[0].balances[0].balance).toBe(30);
  await act("returns", {
    number: 1,
    restock: true,
    lines: [{ sku, quantity: 1 }],
  });
  await act("operations", { control: "close" });
  expect(state.operations?.periods[1].tax).toBe(-bill.tax!);
  expect(state.operations?.periods[0].netSales).toBe(bill.total);
  await act("cash", { cashAction: "open", amount: 0 });
  await act("operations", { control: "close" }, 400);
  await act("staff/setup", {
    manager: "manager-test-1",
    cashier: "cashier-test-2",
  });
  await act("staff/employees", {
    action: "create",
    name: "Nour",
    role: "manager",
    password: "sample-employee-9",
  });
  await act("operations", {
    control: "rules",
    name: "Nour",
    blocked: ["transfer", "sale"],
  });
  await act("staff/logout", {}, 204);
  await act("staff/login", {
    role: "employee",
    name: "Nour",
    password: "sample-employee-9",
  });
  await act("reset", {}, 422);
  await act("operations", move, 422);
  await act("operations", { control: "rules", name: "Nour", blocked: [] }, 422);
  await act("sales", { lines: [{ sku, quantity: 1 }] }, 422);
});

test("mobile warehouse, tax and closing controls", async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 820 });
  await page.goto("/");
  await chooseFeature(page, "الورديات والمصروفات");
  const click = (name: string) =>
    page.getByRole("button", { name, exact: true }).click();
  await click("جرّب الخزينة");
  await page.getByText("المخازن والتحويلات", { exact: true }).click();
  await page.getByLabel("اسم مخزن جديد").fill("المخزن الخلفي");
  await click("إضافة مخزن");
  await expect(page.getByLabel("إلى مخزن")).toContainText("المخزن الخلفي");
  await page.getByLabel("كمية التحويل").fill("1");
  await click("نقل المخزون");
  await click("تأكيد النقل");
  await expect(page.locator(".ops p").first()).toContainText("المخزن الخلفي");
  await page.getByText("بيانات النشاط والضريبة", { exact: true }).click();
  await page.getByLabel("اسم النشاط على الفاتورة").fill("السوبر ماركت");
  await page.getByLabel("نسبة الضريبة المشمولة").fill("10");
  await click("حفظ بيانات النشاط");
  await expect(page.locator(".ops-area [role=status]")).toBeVisible();
  await page.getByText("إقفال الفترة وأرصدة الآجل", { exact: true }).click();
  await click("إقفال الفترة");
  await click("تأكيد الإقفال");
  await expect(page.locator(".ops details summary")).toContainText(
    "صافي البيع",
  );
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
});
