# SystemStore

[نشر الديمو العام وتحديثه](docs/DEPLOY_AR.md) · Build the root Dockerfile for the isolated demo. Use one replica behind HTTPS with health path `/api/health`. Never attach a store database.

[التشغيل بالعربي](docs/RUN_AR.md) · [Web demo](#run-the-web-demo) · [Windows app](#run-the-windows-app) · [Tests](#build-and-test) · [Roadmap](docs/WEB_ROADMAP_AR.md) · [قائمة النواقص](docs/WEB_ROADMAP_AR.md#delivery)

SystemStore is a supermarket point-of-sale and inventory system built by [Ibrahim Al-Batrawshy](https://www.linkedin.com/in/ibrahimal-batrawshy/). Two years working in a supermarket inspired the workflows, from deciding whether a returned item goes back on the shelf to tracking how much a customer still owes.

| Choose a version | What you can try | Where changes go |
| --- | --- | --- |
| **Arabic web demo** | Checkout, printable invoices, returns, products, physical stock counts, purchases, customer and company credit limits, cash shifts, expenses, estimated profit, debt aging and reorder suggestions | An isolated in-memory session lasting up to 30 minutes |
| **Windows desktop** | Arabic and English POS, held carts, multi-item supplier purchases, inventory, customer collections, supplier payments, expenses and cash shifts | SQL Server via EF Core |
| **Local web store** | Empty shop with authenticated staff, durable invoices, inventory, credit, shifts and audit history | Dedicated SQL Server database `SystemStoreWeb` |

**Start with the web demo** to explore 600 sample products without installing SQL Server. It runs locally and needs no sign-in. Use sample data only. Restarting the API clears every demo session. The demo, local store and desktop databases do not synchronize.

To try a shared terminal, select **إعداد الحسابات** and choose two different temporary passwords of 8–128 characters. The primary manager can add named staff under **الموظفين**, change roles, reset employee passwords, disable accounts and review net sales by seller. Sign out and select **موظف** to log in by name. Cashiers can post cash sales and print their own cashier receipts. Additional managers handle credit, refunds, inventory, purchases, shifts, reports and reset. Only one account is active at a time. Reset clears transactions and retains staff credentials until the session expires. Use disposable passwords only.

Open **الخزينة** to enter an opening balance. Otherwise the first cash transaction starts a demo shift with EGP 1,000. Once you close a shift, open the next one manually. Only cash paid or received affects the drawer.

Managers can hold up to 30 baskets without reserving stock. Resume into an empty cart at current prices. Held baskets share the store's lifetime. Card checkout and refunds record payments already confirmed on an external terminal. They do not process cards or change drawer cash.

Under **لوحة التحكم**, select **تقرير الجلسة** for real invoices by year or month (Cairo time) or **نموذج ٢٠٢٦** for the fixed monthly example. Refunds adjust the period of the original sale. Inventory and outstanding balances remain current. Profit estimates use the latest purchase cost available at checkout or the optional opening unit cost. Missing costs trigger a partial report. The [Arabic walkthrough](docs/WEB_ROADMAP_AR.md) includes a worked example.

![Arabic web dashboard showing monthly net sales and stock alerts](docs/images/systemstore-web.png)

Choose **English** or **العربية** in the web header or sign-in screen. The browser remembers your preference. Switching languages keeps your current cart, account and payment method. Product names, customer records and original audit details stay in the language in which they were recorded.

## Run the web demo

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Node.js 24 with npm](https://nodejs.org/). The commands below use PowerShell. Start in the repository root, the folder containing `SystemStore.slnx`, `backend`, `desktop` and `web`.

**Terminal 1 · API**

```powershell
dotnet --version
dotnet run --project backend/src/StoreManagement.API
```

Leave it running on `http://127.0.0.1:5186`. The API serves requests under `/api/v1/demo`. Open the frontend URL below to use the app.

**Terminal 2 · Next.js**

```powershell
cd web
node --version
npm ci
npm run dev
```

Open **[http://127.0.0.1:3000](http://127.0.0.1:3000)** and select **جرّب الديمو**. Next.js forwards `/api/*` to the local API. No connection string, Excel import or environment file is needed.

On later runs, start the API and run `npm run dev` in `web`. Repeat `npm ci` after dependency changes. Use **Ctrl+C** in each terminal to stop. To preview an optimized build, replace `npm run dev` with `npm run build` followed by `npm start`.

For an isolated test run, set `$env:DEMO_API_PORT = '5199'` and `$env:PORT = '3019'` before building the web app and running Playwright. Next.js embeds the API destination in its production build. When switching back to the default API port (5186), rebuild in a terminal without these overrides.

### Try a credit sale in two minutes

1. Open **الآجل**, create a sample customer with **إضافة حساب**, then select **بيع على الحساب**.
2. Search for `QA-0001` or barcode `2900000000018`. Add one pack priced at EGP 11.11. Enter EGP 2 under **مدفوع الآن** and complete the credit sale. The customer owes EGP 9.11.
3. In **الآجل**, collect EGP 3 against the invoice. The balance falls to EGP 6.11. The collection does not count as another sale.
4. In **الفواتير**, return the pack as resalable. The return clears EGP 6.11 of debt, refunds EGP 5 in cash and restores the stock.
5. Choose **ابدأ من جديد** to reset this session.

Supplier balances in the web demo are manual entries. Recording one leaves inventory unchanged. The dashboard uses [216 historical test invoices aggregated by month](web/src/app/history.json) for 2026. Current session sales appear separately at the top of the screen.

## Run the local web store

On Windows, install the demo prerequisites plus SQL Server Express and `sqlcmd`. From the project root run `.\Start-LocalStore.ps1`. The launcher uses Windows authentication and defaults to `.\SQLEXPRESS03`. Pass `-Server '.\SQLEXPRESS'` to select a different local instance. It creates the dedicated database if missing and starts the API on port 5207 and the [local storefront](http://127.0.0.6:3027) on port 3027. The launcher prints both process IDs. Stop those processes before rebuilding or running the launcher again.

On first launch, copy the code from the local file path printed by the launcher, then set the manager and cashier passwords. Keep the code private. It changes on restart until setup succeeds. Add a product and open a shift with the actual drawer balance. Separate browser profiles can sign in as different employees on one API instance. Each employee has one active eight-hour sign-in. Signing in again replaces that employee's previous ticket. Restarting the API requires signing in again. Managers open a separate drawer for each cashier. The main drawer handles management transactions. Concurrent sales against the same revision cannot both commit. Refresh and review the basket after a conflict.

**Back up an existing SystemStoreWeb database before starting the new API.** Startup migrates formats 1 and 2 to 3 in one transaction and checks the reconstructed state before committing. Keep the previous database backup and matching API together for rollback. Check weighed items after upgrading from format 2 because earlier rounding cannot be reversed.

The SQL store uses relational tables for inventory, invoices, accounts, purchases, counts, cash, held baskets, employees and audit records. Invoice history uses server-side paging. Other histories use client-side pages. Only the API needs `STORE_WEB_SQL`. Build Next.js separately with `NEXT_PUBLIC_STORE_MODE=sql`. This API has no demo reset endpoint.

Windows runs standalone by default. With WebView2 installed, use `StoreManagement.Desktop.exe --shared` to open the same web store inside Windows. This mode does not copy or synchronize the standalone database. See the [network and setup guide](docs/RUN_AR.md).

To test persistence before starting the local store, run the following in a separate PowerShell window. The test creates and drops its own uniquely named database and restarts its own API. It requires free ports 5207 and 3027 and permission to create databases.

```powershell
cd web
$env:DEMO_API_PORT='5207'
$env:PORT='3027'
$env:DEMO_PREVIEW='1'
$env:NEXT_PUBLIC_STORE_MODE='sql'
dotnet build ../backend/src/StoreManagement.API -c WebStoreTest
npm.cmd run build
node scripts/test-local-store.mjs
```

## Run the Windows app

[Arabic deployment guide](docs/DELIVERY_AR.md) · [Delivery checklist](docs/WEB_ROADMAP_AR.md#delivery)

After restoring the solution, run `./tools/Build-DesktopPackage.ps1` to create a Windows ZIP in `output`. It includes a per-user PowerShell installer, a SQL backup and restore tool, and the Arabic handover guide. Scheduling is opt-in. The package requires .NET 10 Desktop and ASP.NET Core runtimes plus SQL Server. Test recovery with `./tools/Test-StoreRecovery.ps1` and the extracted release workflow with `./tools/Test-DesktopPackage.ps1 -Zip <archive>` on a test instance of `.\SQLEXPRESS03`. Both use disposable databases and leave test backup files in the SQL backup directory.

Use Windows, the .NET 10 SDK and [SQL Server Express LocalDB](https://learn.microsoft.com/sql/database-engine/configure-windows/sql-server-express-localdb) or a SQL Server instance with Windows authentication. The WPF app connects to SQL Server directly. You can leave the API and Node.js stopped.

From the repository root, use the **same PowerShell window** for setup and launch. The migration command creates or updates the selected database. For a first run choose a new database name.

```powershell
dotnet restore SystemStore.slnx
dotnet tool restore

$env:STOREMANAGEMENT_CONNECTION_STRING = 'Server=(localdb)\MSSQLLocalDB;Database=SystemStoreDemo;Integrated Security=true;TrustServerCertificate=true'
dotnet ef database update --project backend/src/StoreManagement.Persistence --startup-project backend/src/StoreManagement.Persistence
dotnet run --project desktop/StoreManagement.Desktop
```

For SQL Server Express, replace `(localdb)\MSSQLLocalDB` with your instance, for example `.\SQLEXPRESS`, **before** running the migration. The example uses local development settings.

For later launches, repeat the connection string assignment and `dotnet run` in the new terminal. Both EF tooling and WPF fall back to `StoreManagement` on LocalDB when the variable is unset. Check the target before applying migrations. A fresh desktop database has reference data, not the web demo catalog.

### Desktop accounts

The store owner should run setup before giving staff access. Each database with only the unconfigured seed administrator prompts for two different passwords (8–128 characters). The desktop stores password hashes in SQL Server. The .NET 10 SDK includes the ASP.NET Core runtime used by Identity. Framework-dependent installations need both the Windows Desktop and ASP.NET Core 10 runtimes.

* **admin** manages stock, pricing, purchases, customers, shifts, returns, reports and all invoices. Use this account for the walkthrough below.
* **cashier** can sell at the current retail price for cash and review or print invoices issued by this account. Open a shift as admin first, then sign out and sign in as cashier. Signing out discards the current cart.

These permissions apply inside WPF. Restrict direct SQL Server access separately. All staff using the same cashier login share its invoice history.

For individual sales totals, sign in as **admin** and open **الفريق وسجل النشاط**. Choose **حساب جديد**, enter a unique username, role and password, then select **إضافة موظف**. On the sign-in screen, choose **حساب موظف**. Select a staff row as admin to change its role, reset its password or disable the account. The built-in cashier has a fixed role.

Managers can review all-time totals by seller and filter the latest 250 desktop events. Refunds reduce the original seller's net sales. Invoices without an assigned seller are excluded. The activity log starts when this version is used.

In **Inventory → جرد فعلي**, search the default warehouse by name, SKU or barcode. Enter up to 100 counts in base units. Blank cells leave stock unchanged and zero sets the count to zero. Review **الأصناف المعدودة فقط**, supply a reason and confirm. If stock changed during counting, reopen the sheet and verify the affected items before posting. Desktop and web use separate databases.

### Check stock and cash

The migrations add reference data, including the default warehouse, cash register, payment methods, and units. Use this short walkthrough to add sample stock to the demo database.

1. In **Products**, create a sample item such as *Demo Coffee*, with a cost of 20 and a retail price of 30. Use the seeded **Piece** unit.
2. In **Purchasing**, create a sample supplier and open **Receive purchase**. Add 10 pieces of the item at 20 each. You can add other products or units to the same invoice before posting it.
3. In **Cash**, open a shift with an opening balance of 100. In **POS**, search for the item, sell two pieces for 60 cash, and note the invoice number.
4. In **Sale invoices and returns**, open that invoice and return one resalable piece. The refund is 30. **Inventory** should show 9 pieces and the expected closing cash should be 130.

Desktop returns support cash and credit invoices without discounts, tax or repeated product units. A return reduces the unpaid part of the original invoice first. Any cash refund requires an open shift. Purchases accept an immediate cash payment against the new invoice. Managers can open **الأرباح والديون** to review period earnings and current open invoices. See the [Arabic desktop guide](docs/USER_GUIDE_AR.md) for the full workflow.

<details>
<summary>Windows dashboard</summary>

![SystemStore desktop dashboard](docs/images/wpf-Dashboard.png)

</details>

### Upgrade an existing database

Restore a copy of the current database, point `STOREMANAGEMENT_CONNECTION_STRING` at that copy, and run the migration command from the setup section. Review the invoice and cash balances on the copy before scheduling the upgrade of the working database. Older databases should have at most one open shift per register before applying the unique open-shift index.

## Architecture

| Path | Responsibility |
| --- | --- |
| [web](web) | Next.js, React, TypeScript, Tailwind CSS, TanStack Query, Zustand and Playwright |
| [backend/src/StoreManagement.API](backend/src/StoreManagement.API) | ASP.NET Core endpoints, session cookies and [sample catalog](backend/src/StoreManagement.API/catalog.json) |
| [backend/src/StoreManagement.Application](backend/src/StoreManagement.Application) | In-memory demo checkout, returns and account balances |
| [backend/src/StoreManagement.Domain](backend/src/StoreManagement.Domain) | Business entities and domain rules |
| [backend/src/StoreManagement.Persistence](backend/src/StoreManagement.Persistence) | SQL Server mappings, EF migrations and desktop business services |
| [desktop/StoreManagement.Desktop](desktop/StoreManagement.Desktop) | WPF screens, view models, localization and printing |
| [backend/tests](backend/tests) | xUnit and SQL Server integration tests |

## Build and test

**.NET on Windows** · Run from the repository root. SQL integration tests are skipped unless the test server variable is set. To include them, use a local test instance where your account can create and drop databases. The tests use unique temporary database names and clean them up afterward.

```powershell
$env:STOREMANAGEMENT_TEST_SQLSERVER = 'Server=(localdb)\MSSQLLocalDB;Database=master;Integrated Security=true;TrustServerCertificate=true'
dotnet build SystemStore.slnx -c Release
dotnet test SystemStore.slnx -c Release --no-build
```

The [Windows CI workflow](.github/workflows/ci.yml) runs the .NET suite against LocalDB. Web tests run separately.

**Web and API** · Stop both local servers first. Playwright starts the API and the compiled Next.js app. It uses Microsoft Edge on Windows. On other platforms run `npx playwright install chromium` after `npm ci`.

```powershell
cd web
npm ci
npm run build
npm test
```

To test with an already running demo API, leave port 3000 free and set `$env:REUSE_DEMO_API = '1'` before `npm test`.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| The landing page opens but the demo fails | Check terminal 1 for the API on port 5186. Open port 3000 in the browser. |
| Port 3000 or 5186 is busy | Stop the previous instance with Ctrl+C in its terminal. Playwright expects both configured ports. |
| PowerShell blocks `npm.ps1` | Use `npm.cmd ci` and `npm.cmd run dev` in `web`. |
| The SDK or EF tool is missing | Run `dotnet --list-sdks` and check [global.json](global.json). Run `dotnet tool restore` from the root. |
| Desktop shows a different database | Set the connection variable in the terminal that launches WPF. Verify the SQL instance and database name. For LocalDB, check `sqllocaldb info`. |
| Session data disappeared | The API stores demo changes in memory. Expiry, session reset or an API restart clears them. |

## Feedback and customization

For bugs and feature suggestions, [open an issue](https://github.com/ibrahimalbatrawshy-web/StoreSystem/issues). To discuss a custom checkout flow, invoice layout or report for your business, [contact Ibrahim on LinkedIn](https://www.linkedin.com/in/ibrahimal-batrawshy/).
