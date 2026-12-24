// Run from web after building the isolated Next.js SQL preview and the WebStoreTest API.
import assert from "node:assert/strict";
import { execFileSync, spawn } from "node:child_process";
import { randomUUID } from "node:crypto";
import { readFileSync, existsSync } from "node:fs";
import { once } from "node:events";
import { setTimeout as wait } from "node:timers/promises";
import { chromium, expect } from "@playwright/test";
const server = process.env.TEST_SQL_INSTANCE || ".\\SQLEXPRESS03";
const name = "SystemStoreWebTest_" + randomUUID().replaceAll("-", "");
const build =
  process.env.STORE_TEST_BUILD === "StoreSqlTests"
    ? "StoreSqlTests"
    : "WebStoreTest";
const dir = "../backend/src/StoreManagement.API/bin/" + build + "/net10.0/";
const apiPort = Number(process.env.DEMO_API_PORT || 5207);
const port = Number(process.env.PORT || 3027);
const url = "http://127.0.0.1:" + port;
const sql = (command) =>
  execFileSync(
    "sqlcmd",
    ["-S", server, "-E", "-C", "-b", "-t", "300", "-d", "master"],
    {
      input: command + "\nGO\n",
      stdio: ["pipe", "inherit", "inherit"],
      windowsHide: true,
    },
  );
const child = (app, args, env, stderr = "inherit") =>
  spawn(app, args, {
    env: { ...process.env, ...env },
    windowsHide: true,
    stdio: [
      "ignore",
      process.env.STORE_TEST_TRACE ? "inherit" : "ignore",
      stderr,
    ],
  });
async function stop(p) {
  if (!p || p.exitCode !== null || p.signalCode) return;
  const stopped = once(p, "exit");
  p.kill();
  await stopped;
}
async function ready(process, url) {
  for (let i = 0; i < 100; i++) {
    if (process.exitCode !== null)
      throw Error("Server exited: " + process.exitCode);
    try {
      await fetch(url);
      if (process.exitCode === null) return;
    } catch {}
    await wait(150);
  }
  throw Error("Local server unavailable");
}
let api, web, browser;
async function start(expectMismatch = false) {
  api = child(
    "dotnet",
    [dir + "StoreManagement.API.dll"],
    {
      DEMO_API_PORT: String(apiPort),
      STORE_WEB_SQL:
        "Server=" +
        server +
        ";Database=" +
        name +
        ";Integrated Security=true;TrustServerCertificate=true",
    },
    expectMismatch ? "pipe" : "inherit",
  );
  if (expectMismatch) {
    let output = "";
    api.stderr.on("data", (chunk) => (output += chunk));
    await assert.rejects(
      ready(api, "http://127.0.0.1:" + apiPort),
      /Server exited/,
    );
    assert.match(output, /Sales migration reconciliation failed/);
    return;
  }
  await ready(api, "http://127.0.0.1:" + apiPort);
}
for (const p of [port, apiPort]) {
  const listening = await fetch("http://127.0.0.1:" + p).then(
    () => true,
    () => false,
  );
  assert(!listening, "Choose unused ports before running this test");
}
sql("CREATE DATABASE [" + name + "]");
try {
  await start();
  web = child(
    process.execPath,
    [
      "node_modules/next/dist/bin/next",
      "start",
      "-H",
      "127.0.0.1",
      "-p",
      String(port),
    ],
    {
      DEMO_PREVIEW: "1",
      DEMO_API_PORT: String(apiPort),
      NEXT_PUBLIC_STORE_MODE: "sql",
    },
  );
  await ready(web, url);
  if (process.env.STORE_TEST_DESKTOP)
    execFileSync(process.env.STORE_TEST_DESKTOP, ["--check-shared"], {
      windowsHide: true,
      timeout: 30000,
      env: { ...process.env, SYSTEMSTORE_SHARED_URL: url },
    });
  browser = await chromium.launch({
    channel: process.platform === "win32" ? "msedge" : "chromium",
  });
  const page = await browser.newPage({ viewport: { width: 375, height: 812 } });
  page.setDefaultTimeout(7000);
  const post = (route, data) =>
    page.request.post(url + "/api/v1/store/" + route, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  const button = (name) => page.getByRole("button", { name, exact: true });
  assert.equal(
    (await page.request.post(url + "/api/v1/demo/start")).status(),
    404,
  );
  assert.equal((await post("start")).status(), 401);
  const manager = randomUUID(),
    cashier = randomUUID();
  assert.equal(
    (
      await post("staff/setup", { manager, cashier, activation: "wrong" })
    ).status(),
    403,
  );
  await page.goto(url);
  await button("English").click();
  await expect(page.getByLabel("Activation code")).toBeVisible();
  await page.reload();
  await expect(page.getByLabel("Manager password")).toBeVisible();
  await button("العربية").click();
  await page
    .getByLabel("كود التفعيل")
    .fill(readFileSync(dir + "first-run.txt", "utf8").trim());
  await page.getByLabel("كلمة مرور المدير").fill(manager);
  await page.getByLabel("كلمة مرور الكاشير").fill(cashier);
  await button("تفعيل الحسابات والدخول كمدير").click();
  await expect(button("الموظفين")).toBeVisible();
  assert(!existsSync(dir + "first-run.txt"));
  assert.equal((await post("reset")).status(), 404);
  const snapshot = async () => {
    const r = await post("start");
    assert.equal(r.status(), 200);
    return r.json();
  };
  let state = await snapshot();
  assert.equal(state.items.length, 0);
  assert.equal(state.demoOpening, 0);
  async function act(path, data) {
    const r = await post(path, { ...data, version: state.version });
    assert.equal(r.status(), 200, path + " failed with " + r.status());
    state = await r.json();
  }
  const password = randomUUID();
  await act("staff/employees", {
    action: "create",
    name: "Test Employee",
    role: "cashier",
    password,
  });
  await act("products", {
    operation: "create",
    name: "شاي",
    unit: "PCS",
    barcode: "123456789",
    price: 20,
    openingCost: 10,
    category: "Test",
    openingStock: 8,
  });
  const sku = state.items[0].sku,
    lines = [{ sku, quantity: 2 }];
  assert.equal(
    (await post("sales", { version: state.version, lines })).status(),
    422,
  );
  await act("cash", { cashAction: "open", amount: 100 });
  await act("accounts", {
    action: "create",
    name: "Test Client",
    kind: "customer",
  });
  await act("accounts", { action: "setLimit", accountId: 1, creditLimit: 100 });
  await act("accounts", {
    action: "create",
    name: "Test Supplier",
    kind: "supplier",
  });
  await act("purchases", {
    supplierId: 2,
    reference: "P1",
    lines: [{ sku, quantity: 4, cost: 12 }],
    paid: 15,
  });
  await act("sales", { lines, accountId: 1, paid: 10 });
  await act("accounts", {
    action: "payment",
    accountId: 1,
    amount: 5,
    reference: "#1",
  });
  await act("returns", {
    number: 1,
    restock: true,
    lines: [{ sku, quantity: 1 }],
  });
  await act("stock-counts", { reason: "Count", lines: [{ sku, counted: 10 }] });
  await act("cash", { cashAction: "expense", note: "Expense", amount: 5 });
  const previous = state.version;
  await act("sales", { lines });
  assert.equal(
    (await post("sales", { version: previous, lines })).status(),
    409,
  );
  assert.equal(state.items[0].stock, 8);
  assert.equal(state.shifts[0].expected, 135);
  assert.equal(state.accounts[0].balance, 5);
  await act("sales", { lines, card: true });
  assert.equal(state.invoices.at(-1).card, true);
  assert.equal(state.shifts[0].expected, 135);
  await act("returns", {
    number: state.invoices.at(-1).number,
    lines,
    restock: true,
  });
  assert.equal(state.shifts[0].expected, 135);
  assert.equal(state.items[0].stock, 8);
  await act("baskets", { basketAction: "hold", lines, accountId: 1, paid: 5 });
  assert.equal(state.baskets.length, 1);
  const heldId = state.baskets[0].id;
  const audit = await (await post("audit")).json();
  await stop(api);
  // Rebuild both legacy formats in this disposable DB from the just-tested sales.
  // Old snapshots use PascalCase; the API response uses camelCase.
  const legacy = JSON.stringify(
    { ...state, Audit: audit.entries },
    (_, value) =>
      value && typeof value === "object" && !Array.isArray(value)
        ? Object.fromEntries(
            Object.entries(value).map(([k, v]) => [
              k[0].toUpperCase() + k.slice(1),
              v,
            ]),
          )
        : value,
  );
  for (const format of [2, 1]) {
    sql(`USE [${name}];
    IF (SELECT COUNT(*) FROM dbo.WebInvoices) <> 3 OR
       (SELECT COUNT(*) FROM dbo.WebInvoiceLines) <> 3 OR
       (SELECT Stock FROM dbo.WebProducts) <> 8
      THROW 50000,'Incorrect relational balances',1;
    DECLARE @legacy nvarchar(max)=CONVERT(nvarchar(max),0x${Buffer.from(legacy, "utf16le").toString("hex")});
    INSERT dbo.WebAudit SELECT CONVERT(int,JSON_VALUE(value,'$.Id')),value FROM OPENJSON(@legacy,'$.Audit');
    IF ${format}=2 SET @legacy=JSON_MODIFY(JSON_MODIFY(@legacy,'$.Items',JSON_QUERY('[]')),'$.Invoices',JSON_QUERY('[]'));
    UPDATE dbo.WebStore SET FormatVersion=${format},Documents=JSON_MODIFY(@legacy,'$.Audit',NULL),
      Employees=(SELECT [Name],[Role],[Hash],Active FROM dbo.WebEmployees ORDER BY Position FOR JSON PATH);
    ALTER TABLE dbo.WebInvoices DROP CONSTRAINT FK_WebInvoices_Account;
    DROP TABLE dbo.WebCashierSales,dbo.WebEventDetails,dbo.WebEvents,dbo.WebMovements,dbo.WebShifts,dbo.WebBasketLines,dbo.WebBaskets,
        dbo.WebCountLines,dbo.WebCounts,dbo.WebPurchaseLines,dbo.WebPurchases,dbo.WebLimits,dbo.WebEntries,
        dbo.WebAccounts,dbo.WebEmployees,dbo.WebRevision;
    ${
      format === 1
        ? "DROP TABLE dbo.WebInvoiceLines,dbo.WebInvoices,dbo.WebProducts;"
        : `
      ALTER TABLE dbo.WebInvoices DROP COLUMN CairoMonth;
      ALTER TABLE dbo.WebProducts DROP CONSTRAINT CK_WebProducts_Stock;
      ALTER TABLE dbo.WebProducts DROP COLUMN Stock;
      ALTER TABLE dbo.WebProducts ADD Stock decimal(19,0) NOT NULL DEFAULT 8 CHECK(Stock>=0);`
    }
    UPDATE dbo.WebStore SET Documents=JSON_MODIFY(Documents,'$.Sales',-1);`);
    await start(true);
    sql(`USE [${name}];
    IF OBJECT_ID('dbo.WebRevision') IS NOT NULL OR (SELECT FormatVersion FROM dbo.WebStore)<>${format}
      THROW 50000,'Migration did not roll back',1;
    UPDATE dbo.WebStore SET Documents=JSON_MODIFY(Documents,'$.Sales',${state.sales});`);
    await start();
    sql(`USE [${name}];
    IF NOT EXISTS(SELECT 1 FROM dbo.WebStore WHERE FormatVersion=3 AND Documents='{}' AND Employees='[]')
      OR (SELECT COUNT(*) FROM dbo.WebPurchaseLines)<>1 OR (SELECT COUNT(*) FROM dbo.WebCountLines)<>1
      OR (SELECT COUNT(*) FROM dbo.WebAccounts)<>2 OR (SELECT COUNT(*) FROM dbo.WebBasketLines)<>1
      THROW 50000,'Migration incomplete',1;`);
    if (format === 2) await stop(api);
  }
  assert.equal((await post("start")).status(), 401);
  await page.reload();
  await page.getByLabel("كلمة المرور").fill(manager);
  await button("دخول").click();
  await expect(button("الموظفين")).toBeVisible();
  assert.deepEqual(await snapshot(), state);
  const after = await (await post("audit")).json();
  assert.deepEqual(after.entries.slice(1), audit.entries);
  await act("baskets", { basketAction: "resume", id: heldId });
  assert.equal(state.baskets.length, 0);
  await act("baskets", { basketAction: "hold", lines });
  for (const drawer of ["Test Employee", "الكاشير"])
    await act("cash", { cashAction: "open", amount: 50, drawer });
  assert.equal(
    (
      await post("cash", {
        version: state.version,
        cashAction: "open",
        amount: 20,
        drawer: "unknown",
      })
    ).status(),
    400,
  );
  await button("الفواتير").click();
  await expect(page.getByRole("button", { name: "طباعة" })).toBeVisible();
  await post("staff/logout");
  await act("staff/login", {
    role: "employee",
    name: "Test Employee",
    password,
  });
  assert.equal(state.invoices.length, 0);
  assert.deepEqual(state.baskets, []);
  assert.equal(
    (
      await post("baskets", {
        version: state.version,
        basketAction: "hold",
        lines,
      })
    ).status(),
    403,
  );
  assert.equal(
    (
      await post("sales", { version: state.version, lines, card: true })
    ).status(),
    403,
  );
  assert.equal((await post("audit")).status(), 403);
  // Two cookie jars, independent drawers. Simultaneous requests use the same revision.
  const second = await browser.newContext();
  const other = (route, data) =>
    second.request.post(url + "/api/v1/store/" + route, {
      headers: { "X-Store-Demo": "1" },
      data,
    });
  const secondLogin = await other("staff/login", {
    role: "cashier",
    password: cashier,
  });
  assert.equal(secondLogin.status(), 200);
  assert.equal((await secondLogin.json()).version, state.version);
  const single = { version: state.version, lines: [{ sku, quantity: 7 }] };
  await act("sales", single);
  assert.equal(state.items[0].stock, 1);
  const last = { version: state.version, lines: [{ sku, quantity: 1 }] };
  const race = await Promise.all([post("sales", last), other("sales", last)]);
  assert.deepEqual(race.map((r) => r.status()).sort(), [200, 409]);
  assert.equal((await other("sales", last)).status(), 409);
  const firstView = await snapshot();
  const secondView = await (await other("start")).json();
  assert.equal(firstView.items[0].stock, 0);
  assert.equal(firstView.version, secondView.version);
  assert.equal(
    (await post("sales/summary", { version: firstView.version })).status(),
    403,
  );
  const ownPage = await (
    await post("invoices/page", { version: firstView.version })
  ).json();
  assert.equal(ownPage.length, firstView.receipts);
  assert(
    ownPage.every(
      (i) =>
        i.soldBy === firstView.employeeName &&
        i.lines.every((l) => l.unitCost === null),
    ),
  );
  assert.equal(firstView.invoices.length + secondView.invoices.length, 2);
  for (const view of [firstView, secondView]) {
    assert(view.invoices.every((i) => i.soldBy === view.employeeName));
    assert.deepEqual(view.shifts, []);
  }
  assert.equal((await other("staff/logout")).status(), 204);
  assert.equal((await other("start")).status(), 401);
  assert.equal((await snapshot()).role, "cashier");
  await other("staff/login", { role: "manager", password: manager });
  const owner = await (await other("start")).json();
  assert.equal(owner.shifts[0].expected, 135);
  for (const s of owner.shifts.slice(1)) {
    assert.equal(
      s.expected,
      50 +
        owner.invoices
          .filter((i) => i.soldBy === s.drawer)
          .reduce((sum, i) => sum + i.total, 0),
    );
  }
  assert.equal(
    owner.shifts.reduce((sum, s) => sum + s.expected, 0),
    395,
  );
  assert.equal(owner.invoices.length, 5);
  assert.equal(
    (
      await other("staff/employees", {
        action: "disable",
        name: "Test Employee",
      })
    ).status(),
    200,
  );
  assert.equal((await post("start")).status(), 401);
  await second.close();
  await stop(api);
  await start();
  await act("staff/login", { role: "manager", password: manager });
  assert.deepEqual(state.invoices, owner.invoices);
  assert.equal(state.items[0].stock, 0);
  assert.deepEqual(state.shifts, owner.shifts);
  await act("cash", {
    cashAction: "close",
    amount: state.shifts[1].expected,
    drawer: "Test Employee",
  });
  assert.equal(state.shifts[1].difference, 0);
  assert.equal(state.shifts[2].closedAt, null);
  await act("products", {
    operation: "create",
    name: "Rice",
    category: "Food",
    barcode: "00000009",
    unit: "KG",
    price: 5,
    openingStock: 2,
  });
  const rice = state.items[0].sku;
  await act("stock-counts", {
    reason: "Weighed",
    lines: [{ sku: rice, counted: 1.275 }],
  });
  await stop(api);
  await start();
  const beforeRestart = state;
  await act("staff/login", { role: "manager", password: manager });
  assert.deepEqual(state, beforeRestart);
  assert.equal(state.items[0].stock, 1.275);
  // Restore the legacy integer schema on the disposable fixture before restarting.
  await stop(api);
  for (const table of [
    "WebInvoiceLines",
    "WebPurchaseLines",
    "WebBasketLines",
  ]) {
    sql(`USE [${name}];
      DECLARE @drop nvarchar(max)=N'';
      SELECT @drop+=N'ALTER TABLE dbo.${table} DROP CONSTRAINT '+QUOTENAME(name)+N';'
        FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID('dbo.${table}') AND definition LIKE '%Quantity%';
      EXEC sys.sp_executesql @drop;
      ALTER TABLE dbo.${table} ALTER COLUMN Quantity int NOT NULL;
      ${table === "WebInvoiceLines" ? "ALTER TABLE dbo.WebInvoiceLines ALTER COLUMN Returned int NOT NULL; ALTER TABLE dbo.WebInvoiceLines ALTER COLUMN Damaged int NOT NULL;" : ""}
      ALTER TABLE dbo.${table} ADD CHECK(Quantity>0);`);
  }
  await start();
  await act("staff/login", { role: "manager", password: manager });
  assert.deepEqual(state, beforeRestart);
  const large = process.env.STORE_VOLUME_TEST === "1",
    products = large ? 100000 : 12,
    receipts = large ? 1000000 : 112;
  if (large)
    for (let index = 0; index < 10; index++) {
      const drawer = "LoadCashier" + index;
      await act("staff/employees", {
        action: "create",
        name: drawer,
        role: "cashier",
        password,
      });
      await act("cash", { cashAction: "open", amount: 50, drawer });
    }
  await stop(api);
  sql(`USE [${name}];
    SET NOCOUNT ON;
    SELECT TOP (${receipts}) CONVERT(int,ROW_NUMBER() OVER(ORDER BY (SELECT NULL))) n INTO #n
      FROM sys.all_objects a CROSS JOIN sys.all_objects b;
    CREATE UNIQUE CLUSTERED INDEX IX_n ON #n(n);
    INSERT dbo.WebProducts (Sku,Position,[Name],Category,Unit,Barcode,Price,Stock,Archived,OpeningCost)
      SELECT CONCAT('LOAD-',n),n,CONCAT('Test ',n),'Load','PCS',CONCAT('99990000',n),10,100,0,4
      FROM #n WHERE n<=${products - 2};
    INSERT dbo.WebInvoices(Number,CreatedAt,Outstanding,SoldBy,SoldAs,Card,CairoMonth)
      SELECT n,'2025-02-10T10:00:00+00:00',0,'Load','manager',1,'2025-02' FROM #n WHERE n>5;
    INSERT dbo.WebInvoiceLines(InvoiceNumber,Position,Sku,[Name],Unit,Price,Quantity,UnitCost,Returned,Damaged)
      SELECT n,0,'LOAD-1','Test 1','PCS',10,1,4,0,0 FROM #n WHERE n>5;
    UPDATE dbo.WebRevision SET Version=NEWID(),Sales=Sales+${(receipts - 5) * 10};
    IF (SELECT COUNT(*) FROM dbo.WebProducts)<>${products} OR (SELECT COUNT(*) FROM dbo.WebInvoices)<>${receipts}
       THROW 50000,'Volume fixture incomplete',1;`);
  await start();
  const clock = performance.now();
  await act("staff/login", { role: "manager", password: manager });
  const loginMs = performance.now() - clock;
  assert.equal(state.items.length, products);
  assert.equal(state.receipts, receipts);
  assert.equal(state.invoices.length, 50);
  const readPage = async (input) => {
    const response = await post("invoices/page", {
      version: state.version,
      ...input,
    });
    assert.equal(response.status(), 200);
    return response.json();
  };
  const begin = performance.now();
  const rows = await readPage({ before: receipts - 49 });
  const pageMs = performance.now() - begin;
  assert.equal(rows.length, 50);
  assert.equal(rows[0].number, receipts - 50);
  assert.equal((await readPage({ mode: "due", before: 6 }))[0].number, 1);
  assert.equal(
    (
      await post("invoices/page", { version: state.version, limit: 101 })
    ).status(),
    400,
  );
  const reportStart = performance.now();
  const summaryResponse = await post("sales/summary", {
    version: state.version,
  });
  assert.equal(summaryResponse.status(), 200);
  const report = await summaryResponse.json();
  assert.equal(
    report.periods.reduce((n, p) => n + p.receipts, 0),
    receipts,
  );
  assert.equal(
    report.lines.reduce((n, l) => n + (l.quantity - l.returned) * l.price, 0),
    state.sales,
  );
  assert.equal(
    report.sellers.find((s) => s.seller === "Load").count,
    receipts - 5,
  );
  const reportMs = performance.now() - reportStart;
  await act("accounts", {
    action: "payment",
    accountId: 1,
    reference: "#1",
    amount: 5,
  });
  assert.equal((await readPage({ before: 2 }))[0].outstanding, 0);
  await act("returns", {
    number: 2,
    lines: [{ sku, quantity: 1 }],
    restock: true,
  });
  assert.equal(state.items.find((i) => i.sku === sku).stock, 1);
  assert.equal((await readPage({ before: 3 }))[0].refunded, 20);
  const saleStart = performance.now();
  await act("sales", { lines: [{ sku, quantity: 1 }], changedItemsOnly: true });
  assert.equal(state.items.length, 1);
  assert.equal(state.items[0].stock, 0);
  assert.equal(state.receipts, receipts + 1);
  assert.equal(state.invoices.at(-1).number, receipts + 1);
  console.log(
    JSON.stringify({
      products,
      receipts,
      loginMs,
      pageMs,
      reportMs,
      saleMs: performance.now() - saleStart,
    }),
  );
  if (large) {
    const sessions = [];
    for (const clients of [5, 10]) {
      while (sessions.length < clients) {
        const ctx = await browser.newContext();
        const send = (path, data) =>
          ctx.request.post(url + "/api/v1/store/" + path, {
            headers: { "X-Store-Demo": "1" },
            data,
            timeout: 90000,
          });
        const response = await send("staff/login", {
          role: "employee",
          name: "LoadCashier" + sessions.length,
          password,
        });
        assert.equal(response.status(), 200);
        await response.dispose();
        sessions.push(send);
      }
      const startTime = performance.now();
      const results = await Promise.all(
        sessions.map((send) =>
          send("sales", {
            version: state.version,
            card: false,
            changedItemsOnly: true,
            lines: [{ sku: "LOAD-1", quantity: 1 }],
          }),
        ),
      );
      const codes = results.map((r) => r.status()).sort();
      console.log(
        JSON.stringify({
          clients,
          codes,
          elapsedMs: performance.now() - startTime,
        }),
      );
      assert.deepEqual(codes, [200, ...Array(clients - 1).fill(409)]);
      state.version = (await results.find((r) => r.ok()).json()).version;
      let pending = sessions.filter((_, i) => results[i].status() === 409);
      for (const response of results) await response.dispose();
      // Retry only explicit revision conflicts. Share the confirmed revision from the winner in this harness.
      let conflicts = pending.length;
      while (pending.length) {
        const next = await Promise.all(
          pending.map((send) =>
            send("sales", {
              version: state.version,
              changedItemsOnly: true,
              lines: [{ sku: "LOAD-1", quantity: 1 }],
            }),
          ),
        );
        assert.equal(next.filter((r) => r.ok()).length, 1);
        assert(next.every((r) => r.ok() || r.status() === 409));
        state.version = (await next.find((r) => r.ok()).json()).version;
        pending = pending.filter((_, i) => next[i].status() === 409);
        conflicts += pending.length;
        for (const response of next) await response.dispose();
      }
      console.log(
        JSON.stringify({
          clients,
          conflicts,
          allPostedMs: performance.now() - startTime,
        }),
      );
      sql(`USE [${name}]; IF (SELECT Stock FROM dbo.WebProducts WHERE Sku='LOAD-1')<>${clients === 5 ? 95 : 85}
        OR (SELECT COUNT(*) FROM dbo.WebInvoices)<>${receipts + 1 + (clients === 5 ? 5 : 15)} THROW 50000,'Incorrect concurrent stock or receipt count',1;`);
    }
  }
  if (!large) {
    await page.reload();
    await button("الفواتير").click();
    await button("الأقدم").click();
    await expect(page.getByText("#0063").first()).toBeVisible();
    await page.getByLabel("بحث الفواتير").fill("#0001");
    await expect(page.getByText("#0001").first()).toBeVisible();
    await button("لوحة التحكم").click();
    await expect(page.getByText("113 فواتير بيع")).toBeVisible();
    const prior = await snapshot();
    const invoiceLines = [
      { sku, quantity: 3, cost: 8.25 },
      { sku: rice, quantity: 2, cost: 4 },
    ];
    await act("purchases", {
      supplierId: 2,
      reference: "MULTI-1",
      lines: invoiceLines,
      paid: 0,
    });
    await stop(api);
    await start();
    await act("staff/login", { role: "manager", password: manager });
    const saved = state.purchases.filter((p) => p.reference === "MULTI-1");
    assert.equal(saved.length, 1);
    assert.equal(saved[0].total, 32.75);
    assert.deepEqual(
      saved[0].lines.map(({ sku, quantity, cost }) => ({
        sku,
        quantity,
        cost,
      })),
      invoiceLines,
    );
    for (const line of invoiceLines) {
      const find = (i) => i.sku === line.sku;
      assert.equal(
        state.items.find(find).stock,
        prior.items.find(find).stock + line.quantity,
      );
      assert.equal(state.items.find(find).lastCost, line.cost);
    }
    const supplier = (s) => s.accounts.find((a) => a.id === 2);
    assert.equal(supplier(state).balance, supplier(prior).balance + 32.75);
    await act("purchases", {
      supplierId: 2,
      reference: "CARTONS",
      lines: [
        {
          sku,
          quantity: 2,
          cost: 120,
          pack: 12,
          batch: "A1",
          expiry: "2099-01-15",
        },
      ],
    });
    const purchaseNumber = state.purchases.length;
    await act("stock-exits", {
      exitKind: "supplier",
      sku,
      quantity: 12,
      purchaseNumber,
    });
    await act("stock-exits", {
      exitKind: "loss",
      sku,
      quantity: 2,
      purchaseNumber,
    });
    await stop(api);
    await start();
    await act("staff/login", { role: "manager", password: manager });
    const lot = state.purchases.at(-1).lines[0];
    assert.equal(lot.remaining, 10);
    assert.equal(lot.expiry, "2099-01-15");
    assert.equal(lot.batch, "A1");
    assert.equal(lot.pack, 12);
    assert.equal(state.exits.at(-1).value, 20);
    assert.equal(supplier(state).balance, supplier(prior).balance + 152.75);
    const pricing = {
      wholesale: 15,
      minimum: 3,
      discount: 10,
      until: "2099-01-01",
    };
    await act("products", {
      operation: "create",
      name: "Promo",
      category: "Test",
      price: 20,
      unit: "PCS",
      barcode: "778889001122",
      aliases: ["778889001123"],
      openingStock: 5,
      plan: pricing,
    });
    const promo = state.items[0].sku;
    await act("operations", { control: "profile", name: "Store QA", rate: 10 });
    await act("operations", { control: "warehouse", name: "Back" });
    await act("operations", {
      control: "transfer",
      sku: promo,
      from: 0,
      to: 1,
      quantity: 2,
    });
    await act("sales", {
      lines: [{ sku: promo, quantity: 3 }],
      card: true,
      cardPart: 30,
      expectedTotal: 45,
    });
    await stop(api);
    await start();
    await act("staff/login", { role: "manager", password: manager });
    assert.deepEqual(state.items[0].plan, pricing);
    assert.deepEqual(state.items[0].aliases, ["778889001123"]);
    assert.equal(state.operations.stock[0].quantity, 2);
    assert.equal(state.operations.warehouses[1], "Back");
    assert.equal(state.invoices.at(-1).profile.name, "Store QA");
    assert.equal(state.invoices.at(-1).tax, 4.09);
    assert.equal(state.invoices.at(-1).cardPart, 30);
    assert.equal(state.invoices.at(-1).total, 45);
    await act("returns", {
      number: state.invoices.at(-1).number,
      restock: true,
      lines: [{ sku: promo, quantity: 2 }],
    });
    assert.equal(state.invoices.at(-1).refunded, 30);
    assert.equal(state.operations.taxToDate, 1.36);
    const summaryTax = await (
      await post("sales/summary", { version: state.version })
    ).json();
    assert.equal(
      summaryTax.periods.reduce((n, p) => n + p.tax, 0),
      1.36,
    );
    for (const shift of state.shifts.filter((s) => !s.closedAt))
      await act("cash", {
        cashAction: "close",
        drawer: shift.drawer,
        amount: shift.expected,
      });
    await act("operations", { control: "close" });
    await stop(api);
    await start();
    await act("staff/login", { role: "manager", password: manager });
    assert.equal(state.operations.periods.at(-1).tax, 1.36);
    await act("cash", { cashAction: "open", amount: 20 });
    await act("products", {
      operation: "create",
      name: "Weighted",
      category: "Bulk",
      unit: "KG",
      price: 19.98,
      openingStock: 0.5,
      barcode: "123409874550",
    });
    const weight = state.items[0].sku;
    await act("purchases", {
      reference: "KG-QA",
      supplierId: 2,
      lines: [{ sku: weight, quantity: 1.75, cost: 12.34 }],
    });
    const weighted = [{ sku: weight, quantity: 0.25 }];
    await act("baskets", { basketAction: "hold", lines: weighted });
    await act("operations", {
      control: "rules",
      name: "Test Employee",
      blocked: ["sale"],
    });
    await stop(api);
    await start();
    await act("staff/login", { role: "manager", password: manager });
    assert.equal(state.items[0].stock, 2.25);
    assert.equal(state.operations.rules[0].blocked[0], "sale");
    assert.equal(state.baskets[0].lines[0].quantity, 0.25);
    await act("accounts", {
      action: "create",
      kind: "customer",
      name: "FIFO Buyer",
    });
    const buyerId = state.accounts.at(-1).id;
    for (let k = 0; k < 2; k++)
      await act("sales", {
        lines: weighted,
        accountId: buyerId,
        expectedTotal: 5,
      });
    const firstDebt = state.receipts - 1;
    await act("accounts", {
      action: "payment",
      oldestFirst: true,
      accountId: buyerId,
      amount: 7,
    });
    assert.equal(state.invoices.at(-1).outstanding, 3);
    assert.equal(state.invoices.at(-2).outstanding, 0);
    await act("returns", {
      number: firstDebt,
      restock: true,
      lines: [{ sku: weight, quantity: 0.125 }],
    });
    await stop(api);
    await start();
    await act("staff/login", { role: "manager", password: manager });
    assert.equal(state.invoices.at(-2).refunded, 2.5);
    assert.equal(state.items[0].stock, 1.875);
    const weightedReport = await (
      await post("sales/summary", { version: state.version })
    ).json();
    const row = weightedReport.lines.find((l) => l.sku === weight);
    assert.equal(row.grossValue - row.refundValue, 7.5);
    assert.equal(row.quantity, 0.5);
    console.log(
      "Weighted receipt, FIFO, partial refund, restrictions and restart OK",
    );
  }
  console.log(
    "Sales migration, rollback, independent sessions and concurrent last-item checkout OK",
  );
  console.log(
    "SQL restart, UI login, permissions, ledgers, timestamps, inventory and isolation OK",
  );
} finally {
  await browser?.close();
  await stop(web);
  await stop(api);
  sql("DROP DATABASE [" + name + "]");
}
