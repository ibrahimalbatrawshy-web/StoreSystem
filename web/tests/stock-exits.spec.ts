import { test, expect } from "@playwright/test";
import { chooseFeature } from "./feature-picker";

test("mobile receipt, expiry alert and posting a carton return", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  await chooseFeature(page, "استلام المشتريات");
  await button("استلم فاتورة مورد").click();
  await page.getByLabel("اسم المورد").fill("مورد الحليب");
  await button("إضافة المورد").click();
  await expect(page.getByLabel("المورد", { exact: true })).toHaveValue("1");
  await page.getByLabel("رقم فاتورة المورد").fill("M1");
  await page.getByLabel("بحث أصناف الشراء").fill("QA-0001");
  await page.locator(".purchase-match").filter({ visible: true }).click();
  await page.locator(".lot-fields summary").click();
  await page.getByLabel("قطع في الكرتونة").fill("12");
  await page.getByLabel("عدد الكراتين").fill("2");
  await page.getByLabel("تكلفة الكرتونة").fill("120");
  await page.getByLabel("رقم التشغيلة").fill("LOT-001");
  await page
    .getByLabel("تاريخ الصلاحية")
    .fill(new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10));
  await button("استلام البضاعة").click();
  await button("تأكيد الاستلام").click();
  await expect(page.locator(".purchase-history")).toContainText("240.00");
  await page.locator(".exit-panel summary").click();
  await page.locator(".exit-panel .purchase-match").click();
  await page.getByLabel("كراتين مرتجعة").fill("1");
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await button("مراجعة الحركة").click();
  await button("تأكيد الخصم").click();
  await expect(page.locator(".purchase-history summary")).toContainText(
    "120.00",
  );
  await page.getByLabel("نوع الحركة").selectOption("damage");
  await page.getByLabel("فاتورة التوريد").selectOption("1");
  await page.getByLabel("كمية الخصم").fill("2");
  await button("مراجعة الحركة").click();
  await button("تأكيد الخصم").click();
  await expect(page.locator(".exit-panel b")).toContainText("20.00");
});
test("FEFO, packs, supplier credit, refund and write-off", async ({
  request,
}) => {
  const post = async (path: string, data: object = {}) =>
    request.post("/api/v1/demo/" + path, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  let state = await (await post("start")).json();
  const act = async (path: string, data: object, ok = true) => {
    const result = await post(path, { ...data, version: state.version });
    expect(result.status(), path).toBe(ok ? 200 : 400);
    if (ok) state = await result.json();
  };
  const sku = "QA-0001";
  await act("accounts", { action: "create", kind: "supplier", name: "Delta" });
  const purchase = (reference: string, expiry: string, ok = true) =>
    act(
      "purchases",
      {
        reference,
        supplierId: 1,
        paid: 180,
        lines: [
          { sku, quantity: 2, pack: 12, cost: 120, expiry, batch: reference },
        ],
      },
      ok,
    );
  await purchase("old", "2000-01-01", false);
  await purchase("A", "2099-12-31");
  await purchase("B", "2099-06-30");
  expect(state.items[0].stock).toBe(206);
  expect(state.items[0].lastCost).toBe(10);
  await act("sales", { lines: [{ sku, quantity: 2 }] });
  expect(state.purchases[1].lines[0].remaining).toBe(22);
  const exit = { exitKind: "supplier", sku, purchaseNumber: 2, quantity: 12 };
  await act("stock-exits", { ...exit, quantity: 24 }, false);
  await act("stock-exits", exit);
  expect(state.exits[0].cash).toBe(60);
  expect(state.accounts[0].balance).toBe(60);
  await act("stock-exits", exit, false);
  await act("stock-exits", { ...exit, exitKind: "damage", quantity: 3 });
  expect(state.exits[1].value).toBe(30);
  expect(state.purchases[1].lines[0].remaining).toBe(7);
  expect(state.items[0].stock).toBe(189);
});
