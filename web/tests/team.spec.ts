import { test, expect } from "@playwright/test";
const staff = { manager: "demo-manager-01", cashier: "demo-cashier-02" };
const password = "team-demo-only";
test("mobile employee setup, seller receipt and manager performance", async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  await button("جرّب الديمو").click();
  await button("إعداد الحسابات").click();
  await page.getByLabel("كلمة مرور المدير").fill(staff.manager);
  await page.getByLabel("كلمة مرور الكاشير").fill(staff.cashier);
  await button("تفعيل الحسابات والدخول كمدير").click();
  await button("الموظفين").click();
  await page.getByLabel("اسم الموظف").fill("أحمد حسن");
  await page.getByLabel("كلمة مرور مؤقتة").fill(password);
  await button("إضافة الحساب").click();
  const employee = page.getByRole("article", { name: "أحمد حسن" });
  await expect(employee).toContainText("نشط");
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(375);
  await button("مدير · تسجيل الخروج").click();
  await button("تأكيد الخروج").click();
  await button("موظف").click();
  await page.getByLabel("اسم الموظف").fill("أحمد حسن");
  await page.getByLabel("كلمة المرور").fill(password);
  await button("دخول").click();
  await expect(page.locator("nav button")).toHaveCount(2);
  await page.getByLabel("بحث", { exact: true }).fill("QA-0001");
  await page.locator(".item").first().click();
  await button("إتمام البيع النقدي").click();
  await button("عرض الفاتورة").click();
  await expect(page.getByText(/البائع/)).toContainText("أحمد حسن");
  await button("أحمد حسن · تسجيل الخروج").click();
  await button("تأكيد الخروج").click();
  await page.getByLabel("كلمة المرور").fill(staff.manager);
  await button("دخول").click();
  await button("الموظفين").click();
  await expect(employee).toContainText("11.11");
  await employee.getByText("إيقاف الحساب").click();
  await button("تأكيد التعديل").click();
  await expect(employee).toContainText("موقوف");
  await button("سجل العمليات").click();
  await page.getByLabel("بحث في سجل العمليات").fill("أحمد حسن");
  await page.getByLabel("نوع العملية").selectOption("sales");
  await expect(page.locator(".audit-log li")).toContainText("أحمد حسن");
});

test("employee roles, credentials, disable and per-cashier ownership are enforced by the API", async ({
  request,
}) => {
  const post = (path: string, data?: object) =>
    request.post("/api/v1/demo/" + path, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  const manage = (action: string, name: string, more: object = {}) =>
    post("staff/employees", { action, name, ...more });
  const owner = () =>
    post("staff/login", { role: "manager", password: staff.manager });
  const login = (name: string, pw = password) =>
    post("staff/login", { role: "employee", name, password: pw });
  await post("start");
  expect(
    (await manage("create", "Mona", { role: "cashier", password })).status(),
  ).toBe(403);
  await post("staff/setup", staff);
  for (const name of ["Mona", "Salma"])
    expect(
      (await manage("create", name, { role: "cashier", password })).status(),
    ).toBe(200);
  expect(
    (await manage("create", " mona ", { role: "manager", password })).status(),
  ).toBe(409);
  expect((await manage("disable", "المدير")).status()).toBe(400);
  await post("staff/logout");
  for (const name of ["Mona", "Salma"]) {
    const view = await (await login(name)).json();
    expect(view.team).toBeNull();
    expect(view.invoices).toEqual([]);
    expect((await manage("enable", "Mona")).status()).toBe(403);
    const sale = await (
      await post("sales", {
        version: view.version,
        soldBy: "المدير",
        lines: [{ sku: "QA-0001", quantity: 1 }],
      })
    ).json();
    expect(sale.invoices).toHaveLength(1);
    expect(sale.invoices[0].soldBy).toBe(name);
    await post("staff/logout");
  }
  const manager = await (await owner()).json();
  expect(manager.invoices.map((i: { soldBy: string }) => i.soldBy)).toEqual([
    "Mona",
    "Salma",
  ]);
  expect(JSON.stringify(manager.team)).not.toMatch(/password|hash/i);
  await manage("disable", "Mona");
  await post("staff/logout");
  expect((await login("Mona")).status()).toBe(401);
  await owner();
  await manage("enable", "Mona");
  await manage("password", "Mona", { password: "new-demo-key" });
  await manage("role", "Mona", { role: "manager" });
  await post("staff/logout");
  expect((await login("Mona")).status()).toBe(401);
  const promoted = await (await login("mona", "new-demo-key")).json();
  expect(promoted.role).toBe("manager");
  expect(promoted.team).toBeNull();
  expect((await manage("disable", "Salma")).status()).toBe(403);
  const audit = await (await post("audit")).text();
  expect(audit).not.toContain(password);
  expect(audit).not.toContain("new-demo-key");
  const managerSale = await post("sales", {
    version: promoted.version,
    soldAs: "cashier",
    lines: [{ sku: "QA-0001", quantity: 1 }],
  });
  expect(managerSale.status()).toBe(200);
  await post("staff/logout");
  await owner();
  await manage("role", "Mona", { role: "cashier" });
  await post("staff/logout");
  const demoted = await (await login("Mona", "new-demo-key")).json();
  expect(demoted.invoices).toHaveLength(1);
  expect(demoted.invoices[0].number).toBe(1);
  expect(demoted.sales).toBe(11.11);
});
