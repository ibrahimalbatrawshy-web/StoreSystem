# SystemStore

A Windows desktop point-of-sale and inventory application for a supermarket. The Arabic and English interface covers checkout, purchasing, stock, customer credit, and cash shifts.

- Sell by barcode, hold a cart, find an earlier invoice, and reprint its receipt.
- Post a full or partial cash return, record the refund against the open shift, and restock resalable items. The return flow currently supports fully cash-paid invoices without discounts or tax.
- Receive stock, record customer and supplier payments, and reconcile a shift against the cash counted at closing.

## Run on Windows

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [SQL Server Express LocalDB](https://learn.microsoft.com/sql/database-engine/configure-windows/sql-server-express-localdb), or use an existing SQL Server instance. Run these commands from the repository root in PowerShell.

```powershell
dotnet restore SystemStore.slnx
dotnet tool restore

$env:STOREMANAGEMENT_CONNECTION_STRING = 'Server=(localdb)\MSSQLLocalDB;Database=SystemStoreDemo;Integrated Security=true;TrustServerCertificate=true'
dotnet ef database update --project src/StoreManagement.Persistence --startup-project src/StoreManagement.Persistence
dotnet run --project src/StoreManagement.Desktop
```

The runtime and the EF Core tools both read `STOREMANAGEMENT_CONNECTION_STRING`. Without it they use the `StoreManagement` database on LocalDB.

## Try a sale and a return

The migrations add reference data, including the default warehouse, cash register, payment methods, and units. Use this short walkthrough to add sample stock to the demo database.

1. In **Products**, create a sample item such as *Demo Coffee*, with a cost of 20 and a retail price of 30. Use the seeded **Piece** unit.
2. In **Purchasing**, create a sample supplier and receive 10 pieces of the item at 20 each.
3. In **Cash**, open a shift with an opening balance of 100. In **POS**, search for the item, sell two pieces for 60 cash, and note the invoice number.
4. In **Sale invoices and returns**, open that invoice and return one resalable piece. The refund is 30. **Inventory** should show 9 pieces and the expected closing cash should be 130.

The repository also includes a larger staging dataset and its [test data guide](DATABASE_TEST_DATA_GUIDE.md).

## Build and test

```powershell
dotnet build SystemStore.slnx -c Release
dotnet test SystemStore.slnx -c Release
```

To include the SQL Server integration tests, set the connection to a test server where your account can create and drop databases, then run the suite again. The SQL tests create uniquely named temporary databases and remove them on completion.

```powershell
$env:STOREMANAGEMENT_TEST_SQLSERVER = 'Server=(localdb)\MSSQLLocalDB;Database=master;Integrated Security=true;TrustServerCertificate=true'
dotnet test SystemStore.slnx -c Release
```

The Windows CI workflow builds the solution and runs the full suite against LocalDB. The database tests cover a fresh migration, an upgrade with legacy invoice and cash records, transaction rollback, and concurrent sales.

## Project layout

| Project | Responsibility |
| --- | --- |
| `StoreManagement.Desktop` | WPF views, view models, localization, and receipt printing |
| `StoreManagement.Domain` | Business entities and rules |
| `StoreManagement.Persistence` | EF Core mapping, migrations, and application services |
| `StoreManagement.Persistence.Tests` | xUnit unit and SQL Server integration tests |

## Upgrade an existing database

Restore a copy of the current database, point `STOREMANAGEMENT_CONNECTION_STRING` at that copy, and run the migration command from the setup section. Review the invoice and cash balances on the copy before scheduling the upgrade of the working database. Older databases should have at most one open shift per register before applying the unique open-shift index.
