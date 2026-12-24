using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Catalog;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Domain.Sales;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Application.Services;
using Xunit;
using StoreManagement.Persistence.Common.Exceptions;

namespace StoreManagement.Persistence.Tests;

public sealed class FinancialPostingTests
{
    [Fact]
    public void SqlServerModelMatchesMigrationSnapshot()
    {
        using var context = CreateSqlOptions("Server=(localdb)\\MSSQLLocalDB;Integrated Security=true").CreateDbContext();
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void PartialRefundsAllocateRoundingWithoutLosingOrCreatingACent()
    {
        var line = new ReturnableInvoiceLine(1, "Product", "Piece", 3m, 0m, 0.3333m, 1m, 0m);
        var first = line.RefundFor(1m);
        var second = (line with { AlreadyReturned = 1m, Refunded = first }).RefundFor(1m);
        var third = (line with { AlreadyReturned = 2m, Refunded = first + second }).RefundFor(1m);

        Assert.Equal(0.33m, first);
        Assert.Equal(0.34m, second);
        Assert.Equal(1m, first + second + third);
    }

    [Fact]
    public async Task CustomerPaymentRequiresShiftAndCanBeRetriedAfterClosing()
    {
        using var fixture = new StoreDbContextFixture();
        var factory = new TestDbContextFactory(fixture);
        var service = new FinancialPostingService(factory, TestManager.Instance);
        await using var db = fixture.CreateContext();
        var customer = new Customer("CUST", "Customer", new CustomerType("CT", "Retail"));
        customer.SetOpeningBalance(75m);
        var cash = new PaymentMethod("CASH", "Cash", PaymentMethodType.Cash);
        db.AddRange(customer, cash, new CashRegister("REG", "Register", isDefault: true));
        await db.SaveChangesAsync();

        var request = new AccountPaymentRequest(customer.Id, cash.Id, 25m, Guid.NewGuid());
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CollectCustomerPaymentAsync(request));
        Assert.Empty(await db.CustomerPayments.ToListAsync());

        var sessionId = await service.OpenSessionAsync(100m);
        var receipt = await service.CollectCustomerPaymentAsync(request);
        Assert.Equal(0m, await service.CloseSessionAsync(sessionId, 125m));
        Assert.Equal(receipt, await service.CollectCustomerPaymentAsync(request));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CollectCustomerPaymentAsync(request with { Amount = 30m }));

        var payment = await db.CustomerPayments.SingleAsync();
        var statement = await db.CustomerTransactions.SingleAsync();
        var movement = await db.CashTransactions.SingleAsync();
        Assert.Equal(payment.Id, statement.ReferenceId);
        Assert.Equal(50m, statement.RunningBalance);
        Assert.Equal(payment.Id, movement.ReferenceId);
        Assert.Equal(sessionId, movement.CashSessionId);
        Assert.Equal(CashDirection.In, movement.Direction);
        var report = await new ReportService(factory, NullLogger<ReportService>.Instance, TestManager.Instance)
            .GetDailyReportAsync(movement.TransactionDateUtc.ToLocalTime());
        Assert.True(report.IsSuccess, report.Error);
        Assert.Equal(50m, report.Value.TotalCustomerReceivables);
        Assert.Equal(25m, report.Value.NetCashFlow);
        Assert.Equal(0m, report.Value.CashSales);
    }

    [SqlServerFact]
    public async Task LowStockIncludesUnreceivedProductsBeyondTheFirstTen()
    {
        var factory = CreateSqlOptions(TemporaryConnectionString());
        await using var db = factory.CreateDbContext();
        try
        {
            await db.Database.MigrateAsync();
            var category = new Category("TEST", "Test products");
            var unit = new Unit("TEST-UNIT", "Test piece", UnitKind.Count);
            for (int i = 0; i < 12; i++)
                db.Products.Add(new Product($"SKU-{i}", $"Product {i}", category, unit));
            await db.SaveChangesAsync();
            var inventory = new InventoryService(factory, NullLogger<InventoryService>.Instance, TestManager.Instance);
            var low = await inventory.GetLowStockItemsAsync(true);
            Assert.True(low.IsSuccess, low.Error);
            Assert.Equal(12, low.Value.Count);
            Assert.All(low.Value, item => Assert.Equal(0m, item.OnHand));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task UpgradeFromPhaseOnePreservesLegacyInvoiceAndCashLedger()
    {
        await using var db = CreateSqlOptions(TemporaryConnectionString()).CreateDbContext();
        try
        {
            await db.GetService<IMigrator>().MigrateAsync("20261123181749_PhaseOneCurrentModelBaseline");
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO [Cash].[CashSessions] ([CashRegisterId], [OpeningBalance], [OpenedAtUtc], [Status])
                VALUES (1, 100.00, SYSUTCDATETIME(), 1);
                DECLARE @ShiftId bigint = SCOPE_IDENTITY();

                INSERT INTO [Sales].[SalesInvoices]
                    ([InvoiceNumber], [WarehouseId], [CashSessionId], [PriceTypeId], [InvoiceDateUtc], [Status],
                     [Subtotal], [DiscountTotal], [TaxableTotal], [TaxTotal], [GrandTotal], [PaidTotal], [ChangeAmount],
                     [CreatedAtUtc], [IsActive])
                VALUES ('LEGACY-SINV-001', 1, @ShiftId, 1, SYSUTCDATETIME(), 2,
                        75.00, 0, 75.00, 0, 75.00, 75.00, 0, SYSUTCDATETIME(), 1);
                DECLARE @InvoiceId bigint = SCOPE_IDENTITY();

                INSERT INTO [Cash].[CashTransactions]
                    ([CashSessionId], [TransactionType], [Direction], [Amount], [TransactionDateUtc], [ReferenceType], [ReferenceId])
                VALUES (@ShiftId, 2, 1, 75.00, SYSUTCDATETIME(), 2, @InvoiceId);
                """);

            await db.Database.MigrateAsync();
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            var invoice = await db.SalesInvoices.AsNoTracking().SingleAsync(i => i.InvoiceNumber == "LEGACY-SINV-001");
            var shift = await db.CashSessions.AsNoTracking().SingleAsync();
            var movement = await db.CashTransactions.AsNoTracking().SingleAsync();
            Assert.Equal(75m, invoice.GrandTotal);
            Assert.Equal(75m, invoice.PaidTotal);
            Assert.Equal(shift.Id, invoice.CashSessionId);
            Assert.Equal(shift.Id, movement.CashSessionId);
            Assert.Equal(invoice.Id, movement.ReferenceId);
            Assert.Equal(75m, movement.Amount);
            Assert.Equal(0m, await new FinancialPostingService(CreateSqlOptions(db.Database.GetConnectionString()!), TestManager.Instance)
                .CloseSessionAsync(shift.Id, 175m));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task SupplierReceiptPostsMultipleProductsAndUnitsOnlyOnce()
    {
        var connectionString = TemporaryConnectionString();
        var factory = CreateSqlOptions(connectionString);
        await using var db = factory.CreateDbContext();
        try
        {
            await db.Database.MigrateAsync();
            var category = await db.Categories.SingleAsync(c => c.Code == "GROCERY");
            var piece = await db.Units.SingleAsync(u => u.Code == "PCS");
            var box = await db.Units.SingleAsync(u => u.Code == "BOX");
            var coffee = new Product("RECEIPT-COFFEE", "Coffee", category, piece);
            var milk = new Product("RECEIPT-MILK", "Milk", category, piece);
            var coffeePiece = coffee.ProductUnits.Single();
            var coffeeBox = coffee.AddUnit(box, 6m);
            var milkPiece = milk.ProductUnits.Single();
            var supplier = new Supplier("RECEIPT-SUP", "Receipt supplier");
            db.AddRange(coffee, milk, supplier);
            await db.SaveChangesAsync();
            var warehouse = await db.Warehouses.Where(w => w.IsDefault).Select(w => w.Id).SingleAsync();
            var workflow = new PhaseOneWorkflow(db);
            await workflow.ReceivePurchaseAsync(supplier.Id, warehouse, coffee.Id, coffeePiece.Id, 2m, 3m);

            var operationId = Guid.NewGuid();
            PurchaseReceiptLine[] lines =
            [
                new(coffee.Id, coffeePiece.Id, 10m, 4m),
                new(coffee.Id, coffeeBox.Id, 2m, 30m),
                new(milk.Id, milkPiece.Id, 4m, 7.50m)
            ];
            var invalid = new[] { lines[0], lines[2] with { ProductId = coffee.Id } };
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => workflow.ReceivePurchaseAsync(supplier.Id, warehouse, invalid, operationId));

            var failingOptions = new DbContextOptionsBuilder<StoreDbContext>()
                .UseSqlServer(connectionString).AddInterceptors(new FailSecondSave()).Options;
            await using (var failingDb = new StoreDbContext(failingOptions))
            {
                var failed = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    new PhaseOneWorkflow(failingDb).ReceivePurchaseAsync(supplier.Id, warehouse, lines, operationId));
                Assert.Contains("Simulated failure", failed.Message);
            }
            Assert.Equal(1, await db.PurchaseInvoices.CountAsync());
            Assert.Equal(1, await db.SupplierTransactions.CountAsync());
            Assert.Equal(2m, await db.StockBalances.Select(b => b.QuantityBase).SingleAsync());

            var receipt = await workflow.ReceivePurchaseAsync(supplier.Id, warehouse, lines, operationId);
            var replay = await workflow.ReceivePurchaseAsync(supplier.Id, warehouse, lines.Reverse().ToArray(), operationId);
            Assert.Equal(receipt, replay);
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                workflow.ReceivePurchaseAsync(supplier.Id, warehouse, [lines[0] with { Quantity = 9m }], operationId));
            Assert.Equal(130m, receipt.Total);
            Assert.Equal(2, await db.PurchaseInvoices.CountAsync());
            Assert.Equal(3, await db.PurchaseInvoiceLines.CountAsync(l => l.PurchaseInvoiceId == receipt.InvoiceId));
            var balances = await db.StockBalances.AsNoTracking().ToDictionaryAsync(b => b.ProductId);
            Assert.Equal(24m, balances[coffee.Id].QuantityBase);
            Assert.Equal(4.4167m, balances[coffee.Id].AverageCostBase);
            Assert.Equal(4m, balances[milk.Id].QuantityBase);
            Assert.Equal(7.50m, balances[milk.Id].AverageCostBase);
            var movements = await db.StockMovements.AsNoTracking().Where(m => m.SourceDocumentId == receipt.InvoiceId)
                .OrderBy(m => m.Id).ToListAsync();
            Assert.Equal(3, movements.Count);
            var boxMovement = Assert.Single(movements, m => m.QuantityBase == 12m);
            Assert.Equal(5m, boxMovement.UnitCostBase);
            Assert.Equal(12m, boxMovement.QuantityBeforeBase);
            Assert.Equal(24m, boxMovement.QuantityAfterBase);
            var payable = await db.SupplierTransactions.AsNoTracking().SingleAsync(t => t.DocumentId == receipt.InvoiceId);
            Assert.Equal(130m, payable.Debit);
            Assert.Equal(136m, payable.RunningBalance);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task AnalyticsUsesLocalMonthsAndForecastsFromCompletedMonthsAtTheDefaultWarehouse()
    {
        var factory = CreateSqlOptions(TemporaryConnectionString());
        await using var db = factory.CreateDbContext();
        try
        {
            await db.Database.MigrateAsync();
            var category = await db.Categories.SingleAsync(c => c.Code == "GROCERY");
            var piece = await db.Units.SingleAsync(u => u.Code == "PCS");
            var priceType = await db.PriceTypes.SingleAsync(p => p.IsDefault);
            var warehouse = await db.Warehouses.SingleAsync(w => w.IsDefault);
            var other = new Warehouse("OTHER-ANALYTICS", "Other");
            var coffee = new Product("ANALYTICS-COFFEE", "Coffee", category, piece);
            var milk = new Product("ANALYTICS-MILK", "Milk", category, piece);
            db.AddRange(other, coffee, milk);
            await db.SaveChangesAsync();

            var zone = TimeZoneInfo.CreateCustomTimeZone("Analytics UTC+02", TimeSpan.FromHours(2), "Analytics UTC+02", "Analytics UTC+02");
            SalesInvoice Sale(string number, DateTime date, Product product, decimal qty, decimal price, long warehouseId)
            {
                var sale = new SalesInvoice(number, warehouseId, priceType, date);
                sale.AddLine(product, product.ProductUnits.Single(), qty, price);
                sale.Post();
                db.SalesInvoices.Add(sale);
                return sale;
            }
            DateTime Utc(int month, int day, int hour = 0, int minute = 0) =>
                new(2026, month, day, hour, minute, 0, DateTimeKind.Utc);

            Sale("AN-JAN", Utc(1, 31, 21, 59), coffee, 1m, 10m, warehouse.Id);
            var february = Sale("AN-FEB", Utc(1, 31, 22), coffee, 10m, 10m, warehouse.Id);
            Sale("AN-MILK", Utc(2, 10), milk, 4m, 25m, warehouse.Id);
            Sale("AN-OTHER", Utc(2, 11), milk, 1m, 20m, other.Id);
            Sale("AN-MAR", Utc(3, 10), coffee, 2m, 10m, warehouse.Id);
            Sale("AN-MAY", Utc(5, 10), coffee, 100m, 10m, warehouse.Id);
            await db.SaveChangesAsync();

            var returned = new SalesReturn("AN-RTN", warehouse.Id, originalSalesInvoiceId: february.Id);
            var unitId = coffee.ProductUnits.Single().Id;
            returned.AddLine(coffee.Id, unitId, 3m, 3m, 10m, 0m, SalesReturnCondition.Resalable);
            returned.AddLine(coffee.Id, unitId, 1m, 1m, 10m, 0m, SalesReturnCondition.Damaged);
            returned.Post();
            db.SalesReturns.Add(returned);
            db.Entry(returned).Property(x => x.CreatedAtUtc).CurrentValue = Utc(3, 20);
            var stock = new StockBalance(warehouse.Id, coffee.Id);
            stock.ApplyMovement(1m, 5m, false, Utc(5, 11));
            db.StockBalances.Add(stock);
            db.Entry(stock).Property(s => s.ReservedBase).CurrentValue = 1m;
            await db.SaveChangesAsync();

            var service = new SalesAnalyticsService(factory, TestManager.Instance);
            var today = new DateTime(2026, 5, 15);
            var report = await service.LoadAsync(2026, 2, today, zone, false);
            Assert.Equal(12, report.Year.Count);
            Assert.Equal(10m, report.Year[0].Sales);
            Assert.Equal(220m, report.Month.Sales);
            Assert.Equal(3, report.Month.InvoiceCount);
            var coffeeShare = Assert.Single(report.Products, p => p.Sku == coffee.SKU);
            Assert.Equal(10m, coffeeShare.SoldQuantity);
            Assert.Equal(45.45m, decimal.Round(coffeeShare.SharePercent, 2));
            Assert.Equal(-20m, report.Year[2].NetSales);
            Assert.Equal(0m, report.Year[3].Sales);
            Assert.Equal(1_000m, report.Year[4].Sales);
            Assert.Equal(new DateTime(2026, 6, 1), report.Forecast.TargetMonth);
            Assert.Equal(3, report.Forecast.HistoryMonths);
            var coffeeOrder = Assert.Single(report.Forecast.Suggestions, p => p.Sku == coffee.SKU);
            Assert.Equal(0m, coffeeOrder.Available);
            Assert.Equal(3m, coffeeOrder.ExpectedDemand);
            Assert.Equal(3m, coffeeOrder.SuggestedQuantity);
            Assert.Equal(2m, Assert.Single(report.Forecast.Suggestions, p => p.Sku == milk.SKU).SuggestedQuantity);

            var march = await service.LoadAsync(2026, 3, today, zone, false);
            var returnedProduct = Assert.Single(march.Products);
            Assert.Equal(40m, returnedProduct.Returns);
            Assert.Equal(-20m, returnedProduct.NetSales);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task SqlServerPostsAndReconcilesAShiftAndRollsBackAPartialSave()
    {
        var connectionString = TemporaryConnectionString();
        var factory = CreateSqlOptions(connectionString);
        await using var setup = factory.CreateDbContext();
        try
        {
            await setup.Database.MigrateAsync();
            var category = new Category("TEST", "Test products");
            var product = new Product("TEST-SKU", "Test product", category, new Unit("TEST-UNIT", "Test piece", UnitKind.Count));
            var customer = new Customer("TEST-CUSTOMER", "Customer", new CustomerType("TEST-TYPE", "Retail"));
            var supplier = new Supplier("TEST-SUPPLIER", "Supplier");
            setup.AddRange(product, customer, supplier);
            await setup.SaveChangesAsync();
            var warehouseId = await setup.Warehouses.Where(w => w.IsDefault).Select(w => w.Id).SingleAsync();
            var cashId = await MethodIdAsync(setup, "CASH");
            var cardId = await MethodIdAsync(setup, "CARD");
            var creditId = await MethodIdAsync(setup, "CREDIT");
            var expenseCategoryId = await setup.ExpenseCategories.Select(e => e.Id).FirstAsync();
            var unit = product.ProductUnits.Single();
            var purchase = await new PhaseOneWorkflow(setup)
                .ReceivePurchaseAsync(supplier.Id, warehouseId, product.Id, unit.Id, 10m, 8m);

            var posting = new FinancialPostingService(factory, TestManager.Instance);
            var sales = new SalesService(factory, NullLogger<SalesService>.Instance, TestManager.Instance);
            var shiftId = await posting.OpenSessionAsync(100m);
            var items = new[] { new CartItemDto(product.Id, unit.Id, product.SKU, product.Name, "Piece", 1m, 20m) };
            var cashSale = await sales.PostSaleAsync(new PostSaleRequest([items[0] with { Quantity = 2m }], cashId, 50m));
            Assert.True(cashSale.IsSuccess, cashSale.Error);
            var cardSale = await sales.PostSaleAsync(new PostSaleRequest(items, cardId, 20m));
            Assert.True(cardSale.IsSuccess, cardSale.Error);
            var creditSale = await sales.PostSaleAsync(new PostSaleRequest(items, creditId, 0m, customer.Id));
            Assert.True(creditSale.IsSuccess, creditSale.Error);

            var customerPayment = new AccountPaymentRequest(customer.Id, cashId, 12m, Guid.NewGuid());
            var failingOptions = new DbContextOptionsBuilder<StoreDbContext>()
                .UseSqlServer(connectionString).AddInterceptors(new FailSecondSave()).Options;
            var failingPosting = new FinancialPostingService(new OptionsFactory(failingOptions), TestManager.Instance);
            await Assert.ThrowsAsync<InvalidOperationException>(() => failingPosting.CollectCustomerPaymentAsync(customerPayment));
            Assert.Empty(await setup.CustomerPayments.AsNoTracking().ToListAsync());
            Assert.Equal(0m, await setup.SalesInvoices.Where(i => i.Id == creditSale.Value.InvoiceId).Select(i => i.PaidTotal).SingleAsync());

            var receipt = await posting.CollectCustomerPaymentAsync(customerPayment);
            Assert.Equal(receipt, await posting.CollectCustomerPaymentAsync(customerPayment));
            await posting.PaySupplierAsync(new AccountPaymentRequest(supplier.Id, cashId, 15m, Guid.NewGuid()));
            await posting.PostExpenseAsync(new ExpensePostingRequest(expenseCategoryId, 7m, "Test expense", Guid.NewGuid()));
            Assert.Equal(0m, await posting.CloseSessionAsync(shiftId, 130m));

            var shift = await setup.CashSessions.AsNoTracking().SingleAsync(s => s.Id == shiftId);
            Assert.Equal(130m, shift.ExpectedClosingBalance);
            Assert.Equal(TestManager.Instance.CurrentUserId, shift.OpenedByUserId);
            Assert.Equal(TestManager.Instance.CurrentUserId, shift.ClosedByUserId);
            Assert.Equal(4, await setup.CashTransactions.CountAsync(t => t.CashSessionId == shiftId));
            Assert.Equal(12m, await setup.SalesInvoices.Where(i => i.Id == creditSale.Value.InvoiceId).Select(i => i.PaidTotal).SingleAsync());
            Assert.Equal(15m, await setup.PurchaseInvoices.Where(i => i.Id == purchase.InvoiceId).Select(i => i.PaidTotal).SingleAsync());
            Assert.Equal(65m, await setup.SupplierTransactions.Where(t => t.TransactionType == SupplierTransactionType.Payment)
                .Select(t => t.RunningBalance).SingleAsync());
            Assert.Equal(6m, await setup.StockBalances.Select(s => s.QuantityBase).SingleAsync());

            var largeItems = new[] { items[0] with { Quantity = 5m } };
            var competingSales = await Task.WhenAll(
                sales.PostSaleAsync(new PostSaleRequest(largeItems, creditId, 0m, customer.Id)),
                sales.PostSaleAsync(new PostSaleRequest(largeItems, creditId, 0m, customer.Id)));
            Assert.Single(competingSales, result => result.IsSuccess);
            Assert.Equal(1m, await setup.StockBalances.Select(s => s.QuantityBase).SingleAsync());

            var history = new SalesHistoryService(factory, TestManager.Instance);
            var oldInvoice = cashSale.Value;
            var fromSearch = Assert.Single(await history.SearchAsync(oldInvoice.InvoiceNumber, null, isArabic: false));
            Assert.Equal(oldInvoice.InvoiceId, fromSearch.Id);
            var replayReceipt = await sales.GetSaleDetailsAsync(oldInvoice.InvoiceId);
            Assert.True(replayReceipt.IsSuccess, replayReceipt.Error);
            Assert.Equal(40m, replayReceipt.Value.Items.Single().LineTotal);
            Assert.Equal(10m, replayReceipt.Value.ChangeAmount);
            Assert.Equal("آجل", (await sales.GetSaleDetailsAsync(creditSale.Value.InvoiceId, isArabic: true)).Value.PaymentMethodName);
            var cashReturn = new InvoiceReturnRequest(oldInvoice.InvoiceId, Guid.NewGuid(), [new(unit.Id, 1m, true)], 20m);
            Assert.Equal("ReturnMissingShift", (await history.PostReturnAsync(cashReturn)).ErrorCode);
            var secondShift = await posting.OpenSessionAsync(50m);
            Assert.Equal("ReturnPriceChanged",
                (await history.PostReturnAsync(cashReturn with { ExpectedRefund = 19m })).ErrorCode);
            var resalable = await history.PostReturnAsync(cashReturn);
            Assert.True(resalable.IsSuccess, resalable.Error);
            Assert.Equal(resalable.Value.Number, (await history.PostReturnAsync(cashReturn)).Value.Number);
            Assert.Equal(1m, (await history.GetReturnsAsync(oldInvoice.InvoiceId)).Lines.Single().Remaining);
            Assert.Equal(0m,(await history.GetReturnsAsync(cardSale.Value.InvoiceId)).RemainingCash);
            var damaged = await history.PostReturnAsync(cashReturn with
            {
                OperationId = Guid.NewGuid(),
                Items = [new(unit.Id, 1m, false)]
            });
            Assert.True(damaged.IsSuccess, damaged.Error);
            Assert.Equal("ReturnQuantityExceeded",
                (await history.PostReturnAsync(cashReturn with { OperationId = Guid.NewGuid() })).ErrorCode);

            Assert.Equal(2m, await setup.StockBalances.Select(s => s.QuantityBase).SingleAsync());
            var restored = await setup.StockMovements.SingleAsync(m => m.MovementType == StockMovementType.SalesReturn);
            Assert.Equal(1m, restored.QuantityBase);
            Assert.Equal(0m, (await history.GetReturnsAsync(oldInvoice.InvoiceId)).Lines.Single().Remaining);
            Assert.Equal(0m, await posting.CloseSessionAsync(secondShift, 10m));
            var report = await new ReportService(factory, NullLogger<ReportService>.Instance, TestManager.Instance).GetDailyReportAsync(DateTime.Now);
            Assert.True(report.IsSuccess, report.Error);
            Assert.Equal(40m, report.Value.TotalReturns);
            Assert.Equal(180m, report.Value.TotalSales);
            Assert.Equal(40m, report.Value.CashSales);
            Assert.Equal(120m, report.Value.CreditSales);
            Assert.Equal(-10m, report.Value.NetCashFlow);
            Assert.Equal(108m, report.Value.TotalCustomerReceivables);
            Assert.Equal(65m, report.Value.TotalSupplierPayables);
            var cardReturn=cashReturn with { InvoiceId=cardSale.Value.InvoiceId,OperationId=Guid.NewGuid(),ExpectedCash=0 };
            var refunded=await history.PostReturnAsync(cardReturn);
            Assert.True(refunded.IsSuccess,refunded.Error);
            Assert.Equal(refunded.Value.Number,(await history.PostReturnAsync(cardReturn)).Value.Number);
            Assert.Equal(3m,await setup.StockBalances.Select(s=>s.QuantityBase).SingleAsync());
        }
        finally
        {
            await setup.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task DesktopRolesProtectSalesAndInvoiceOwnershipAcrossSessions()
    {
        var factory = CreateSqlOptions(TemporaryConnectionString());
        await using var db = factory.CreateDbContext();
        try
        {
            await db.Database.MigrateAsync();
            var auth = new AuthorizationService(factory);
            var managerKey = Guid.NewGuid().ToString();
            var cashierKey = Guid.NewGuid().ToString();
            Assert.True(await auth.NeedsSetupAsync());
            Assert.Equal(LoginResult.Invalid, await auth.SetupAsync(managerKey, managerKey));
            Assert.Equal(LoginResult.Success, await auth.SetupAsync(managerKey, cashierKey));
            Assert.False(await auth.NeedsSetupAsync());
            Assert.Equal(LoginResult.AlreadyConfigured, await auth.SetupAsync(cashierKey, managerKey));
            var posting = new FinancialPostingService(factory, auth);
            var sales = new SalesService(factory, NullLogger<SalesService>.Instance, auth);
            var history = new SalesHistoryService(factory, auth);
            await Assert.ThrowsAsync<UnauthorizedActionException>(() => history.SearchAsync("", null, true));
            Assert.Equal(LoginResult.Success, await auth.LoginAsync("admin", managerKey));
            await posting.OpenSessionAsync(100m);

            var product = new Product("SKU", "Product", new Category("TEST", "Test"), new Unit("TEST-UNIT", "Test piece", UnitKind.Count));
            var unit = product.ProductUnits.Single();
            unit.SetDefaultPrices(8m, 20m);
            var supplier = new Supplier("TEST", "Supplier");
            db.AddRange(product, supplier);
            await db.SaveChangesAsync();
            var warehouseId = await db.Warehouses.Where(w => w.IsDefault).Select(w => w.Id).SingleAsync();
            await new PhaseOneWorkflow(db).ReceivePurchaseAsync(supplier.Id, warehouseId, product.Id, unit.Id, 10m, 8m);
            var cash = await MethodIdAsync(db, "CASH");
            var item = new CartItemDto(product.Id, unit.Id, product.SKU, product.Name, "Piece", 1m, 20m);
            var request = new PostSaleRequest([item], cash, 20m);
            var first = await sales.PostSaleAsync(request);
            Assert.True(first.IsSuccess, first.Error);
            auth.SignOut();
            await Assert.ThrowsAsync<UnauthorizedActionException>(() => sales.PostSaleAsync(request));
            Assert.Equal(LoginResult.Invalid, await auth.LoginAsync("admin", cashierKey));
            Assert.Equal(LoginResult.Success, await auth.LoginAsync("cashier", cashierKey));
            await Assert.ThrowsAsync<UnauthorizedActionException>(() => posting.OpenSessionAsync(0m));
            Assert.Empty(await history.SearchAsync("", null, true));
            Assert.False((await sales.GetSaleDetailsAsync(first.Value.InvoiceId)).IsSuccess);
            Assert.False((await sales.PostSaleAsync(new PostSaleRequest([item], await MethodIdAsync(db, "CARD"), 20m))).IsSuccess);
            Assert.False((await sales.PostSaleAsync(new PostSaleRequest([item with { UnitPrice = 1m }], cash, 1m))).IsSuccess);
            var second = await sales.PostSaleAsync(request);
            Assert.True(second.IsSuccess, second.Error);
            var id = second.Value.InvoiceId;
            Assert.Equal(id, Assert.Single(await history.SearchAsync("", null, true)).Id);
            Assert.Equal("ManagerReturnsOnly", (await history.GetReturnsAsync(id)).BlockReason);
            await Assert.ThrowsAsync<UnauthorizedActionException>(() => history.PostReturnAsync(new(id, Guid.NewGuid(), [], 0m)));
            for (var i = 0; i < 5; i++)
                Assert.Equal(LoginResult.Invalid, await auth.LoginAsync("cashier", managerKey));
            Assert.Equal(LoginResult.Wait, await auth.LoginAsync("cashier", cashierKey));
            Assert.Equal(LoginResult.Success, await auth.LoginAsync("admin", managerKey));
            Assert.Equal(2, (await history.SearchAsync("", null, true)).Count);
            var staff = new StaffService(factory, auth);
            var row = (await staff.ListAsync()).Single(u => u.Name == "cashier");
            Assert.Equal(1, row.Invoices);
            Assert.Equal(20m, row.Net);
            await history.PostReturnAsync(new(id, Guid.NewGuid(), [new(unit.Id, 1m, true)], 20m));
            Assert.Equal(0m, (await staff.ListAsync()).Single(u => u.Name == "cashier").Net);
            Assert.Contains(await staff.ActivityAsync(), a => a.Actor == "cashier" && a.Action == "Sale");
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task CountReconcilesStockOnceAndRejectsStaleSheets()
    {
        var factory = CreateSqlOptions(TemporaryConnectionString());
        await using var db = factory.CreateDbContext();
        try
        {
            await db.Database.MigrateAsync();
            var auth = new AuthorizationService(factory);
            var key = Guid.NewGuid().ToString();
            var cashier = Guid.NewGuid().ToString();
            await auth.SetupAsync(key, cashier);
            var counts = new StockCountService(factory, auth);
            await auth.LoginAsync("cashier", cashier);
            await Assert.ThrowsAsync<UnauthorizedActionException>(() => counts.LoadAsync(true));
            await auth.LoginAsync("admin", key);
            var product = new Product("SKU", "Product", new Category("TEST", "Test"), new Unit("TEST-UNIT", "Test piece", UnitKind.Count));
            product.ProductUnits.Single().SetDefaultPrices(8m, 20m);
            db.Products.Add(product);
            await db.SaveChangesAsync();
            var sheet = await counts.LoadAsync(true);
            var item = sheet.Items.Single(p => p.SKU == "SKU");
            await Assert.ThrowsAsync<ArgumentException>(() => counts.PostAsync(sheet.WarehouseId, [new(item, 1.5m)], "bad"));
            await counts.PostAsync(sheet.WarehouseId, [new(item, 10m)], "initial");
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => counts.PostAsync(sheet.WarehouseId, [new(item, 8m)], "stale"));
            item = (await counts.LoadAsync(false)).Items.Single(p => p.SKU == "SKU");
            await counts.PostAsync(sheet.WarehouseId, [new(item, 7m)], "shortage");
            var balance = await db.StockBalances.SingleAsync(b => b.ProductId == product.Id);
            Assert.Equal(7m, balance.QuantityBase);
            Assert.Equal(8m, balance.AverageCostBase);
            Assert.Equal(2, await db.StockCountDocuments.CountAsync());
            Assert.Equal(2, await db.AuditEntries.CountAsync(a => a.Action == "StockCount"));
            Assert.Equal(-3m, (await db.StockMovements.OrderByDescending(m => m.Id).FirstAsync()).QuantityBase);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [SqlServerFact]
    public async Task StaffChangesRequireOwnerAndInvalidatePreviousAccess()
    {
        var factory = CreateSqlOptions(TemporaryConnectionString());
        await using var db = factory.CreateDbContext();
        try
        {
            await db.Database.MigrateAsync();
            var owner = new AuthorizationService(factory);
            var key = Guid.NewGuid().ToString();
            var password = Guid.NewGuid().ToString();
            await owner.SetupAsync(key, Guid.NewGuid().ToString());
            Assert.Equal(LoginResult.Success, await owner.LoginAsync("admin", key));
            var team = new StaffService(factory, owner);
            await team.SaveAsync(null, "نور", AppRole.Manager, true, password);
            async Task<StaffRow> Read() => (await team.ListAsync()).Single(x => x.Name == "نور");
            var initial = await Read();
            var other = new AuthorizationService(factory);
            var limited = new StaffService(factory, other);
            Assert.Equal(LoginResult.Success, await other.LoginAsync("نور", password));
            await Assert.ThrowsAsync<UnauthorizedActionException>(() => limited.SaveAsync(null, "x", AppRole.Manager, true, password));
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => team.SaveAsync(initial, "نور", AppRole.Cashier, true, ""));
            await team.SaveAsync(await Read(), "نور", AppRole.Cashier, true, "");
            await Assert.ThrowsAsync<UnauthorizedActionException>(() => limited.ListAsync());
            Assert.Equal(LoginResult.Success, await other.LoginAsync("نور", password));
            Assert.Equal(AppRole.Cashier, other.CurrentRole);
            await Assert.ThrowsAsync<UnauthorizedActionException>(() => limited.ActivityAsync());
            await team.SaveAsync(await Read(), "نور", AppRole.Cashier, false, "");
            await Assert.ThrowsAsync<UnauthorizedActionException>(() => other.EnsureCurrentAsync(AppRole.Cashier, "sale"));
            Assert.Equal(LoginResult.Invalid, await other.LoginAsync("نور", password));
            var replacement = Guid.NewGuid().ToString();
            await team.SaveAsync(await Read(), "نور", AppRole.Cashier, true, replacement);
            Assert.Equal(LoginResult.Invalid, await other.LoginAsync("نور", password));
            Assert.Equal(LoginResult.Success, await other.LoginAsync("نور", replacement));
            Assert.Contains(await team.ActivityAsync(), x => x.Action == "ResetPassword" && x.Reference == "نور");
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [SqlServerFact]
    public async Task ReceiptPaymentAndCreditReturnsReconcileWithDrawerAndLedgers()
    {
        var factory = CreateSqlOptions(TemporaryConnectionString());
        await using var db = factory.CreateDbContext();
        try
        {
            await db.Database.MigrateAsync();
            var product = new Product("SKU", "Product", new Category("TEST", "Test"), new Unit("TEST-UNIT", "Test piece", UnitKind.Count));
            var unit = product.ProductUnits.Single();
            unit.SetDefaultPrices(8m, 20m);
            var supplier = new Supplier("TEST", "Supplier");
            var customer = new Customer("CUST", "Customer", new CustomerType("CT", "Retail"));
            db.AddRange(product, supplier, customer);
            await db.SaveChangesAsync();
            var warehouse = await db.Warehouses.Where(w => w.IsDefault).Select(w => w.Id).SingleAsync();
            var posting = new FinancialPostingService(factory, TestManager.Instance);
            var operation = Guid.NewGuid();
            async Task Receive(decimal paid)
            {
                await using var ctx = factory.CreateDbContext();
                await new PhaseOneWorkflow(ctx, 1).ReceivePurchaseAsync(supplier.Id, warehouse,
                    [new(product.Id, unit.Id, 10m, 8m)], operation, cashPaid: paid);
            }
            await Assert.ThrowsAsync<InvalidOperationException>(() => Receive(30m));
            var shift = await posting.OpenSessionAsync(50m);
            await Assert.ThrowsAsync<InvalidOperationException>(() => Receive(60m));
            Assert.Empty(await db.PurchaseInvoices.ToListAsync());
            Assert.Empty(await db.StockBalances.ToListAsync());
            await Receive(30m);
            await Receive(30m);
            await Assert.ThrowsAsync<InvalidOperationException>(() => Receive(20m));
            Assert.Equal(30m, (await db.PurchaseInvoices.SingleAsync()).PaidTotal);
            Assert.Equal(50m, await db.SupplierTransactions.OrderByDescending(t => t.Id).Select(t => t.RunningBalance).FirstAsync());
            Assert.Equal(0m, await posting.CloseSessionAsync(shift, 20m));
            var sales = new SalesService(factory, NullLogger<SalesService>.Instance, TestManager.Instance);
            var history = new SalesHistoryService(factory, TestManager.Instance);
            var item = new CartItemDto(product.Id, unit.Id, product.SKU, product.Name, "Piece", 3m, 20m);
            var sale = await sales.PostSaleAsync(new PostSaleRequest([item], await MethodIdAsync(db, "CREDIT"), 0m, customer.Id));
            Assert.True(sale.IsSuccess, sale.Error);
            var id = sale.Value.InvoiceId;
            Assert.Equal("admin", (await sales.GetSaleDetailsAsync(id)).Value.Seller);
            var first = new InvoiceReturnRequest(id, Guid.NewGuid(), [new(unit.Id, 1m, true)], 20m, 20m);
            var result = await history.PostReturnAsync(first);
            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal(40m, (await history.GetReturnsAsync(id)).Outstanding);
            var reports = new BusinessReportService(factory, TestManager.Instance);
            var open = await reports.OpenInvoicesAsync(true);
            Assert.Equal(40m, open.Single(i => !i.Supplier).Balance);
            Assert.Equal(50m, open.Single(i => i.Supplier).Balance);
            shift = await posting.OpenSessionAsync(10m);
            var method = await MethodIdAsync(db, "CASH");
            await posting.CollectCustomerPaymentAsync(new(customer.Id, method, 30m, Guid.NewGuid()));
            var second = first with { OperationId = Guid.NewGuid() };
            Assert.Equal("ReturnSplitChanged", (await history.PostReturnAsync(second)).ErrorCode);
            second = second with { ExpectedDebtReduction = 10m };
            Assert.True((await history.PostReturnAsync(second)).IsSuccess);
            Assert.True((await history.PostReturnAsync(second)).IsSuccess);
            Assert.Equal(0m, await db.CustomerTransactions.SumAsync(t => t.Debit - t.Credit));
            Assert.Equal(0m, await posting.CloseSessionAsync(shift, 30m));
            Assert.Equal(9m, (await db.StockBalances.SingleAsync()).QuantityBase);
            Assert.True(Assert.Single(await reports.OpenInvoicesAsync(false)).Supplier);
            var earnings = await reports.EarningsAsync(DateTime.Today.AddDays(-1), DateTime.Today);
            Assert.Equal(20m, earnings.NetSales);
            Assert.Equal(8m, earnings.Cost);
            Assert.Equal(12m, earnings.Net);
            shift = await posting.OpenSessionAsync(50m);
            var categoryId = await db.ExpenseCategories.Select(e => e.Id).FirstAsync();
            await posting.PostExpenseAsync(new(categoryId, 3m, "Delivery", Guid.NewGuid()));
            var damaged = new InvoiceReturnRequest(id, Guid.NewGuid(), [new(unit.Id, 1m, false)], 20m, 0m);
            Assert.True((await history.PostReturnAsync(damaged)).IsSuccess);
            var afterDamage = await reports.EarningsAsync(DateTime.Today.AddDays(-1), DateTime.Today);
            Assert.Equal(0m, afterDamage.NetSales);
            Assert.Equal(8m, afterDamage.Cost);
            Assert.Equal(-11m, afterDamage.Net);
            Assert.Equal(9m, (await db.StockBalances.AsNoTracking().SingleAsync()).QuantityBase);
            Assert.Equal(0m, await posting.CloseSessionAsync(shift, 27m));
            Assert.Equal(0m, (await reports.EarningsAsync(DateTime.Today.AddDays(-3), DateTime.Today.AddDays(-2))).Net);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [SqlServerFact]
    public async Task WebAndDesktopReconcileTradingDayWithDepositAndDamage()
    {
        var factory = CreateSqlOptions(TemporaryConnectionString());
        await using var db = factory.CreateDbContext();
        try
        {
            await db.Database.MigrateAsync();
            var product = new Product("QA-0001", "Sugar", new Category("FOOD", "Food"),
                new Unit("TEST-UNIT", "Test piece", UnitKind.Count));
            var unit = product.ProductUnits.Single();
            unit.SetDefaultPrices(8m, 11.11m);
            var supplier = new Supplier("SUP", "Supplier");
            var customer = new Customer("CUST", "Customer", new CustomerType("CT", "Retail"));
            customer.SetCreditLimit(9.11m);
            db.AddRange(product, supplier, customer);
            await db.SaveChangesAsync();
            var web = new global::StoreManagement.Application.DemoStore([
                new(product.SKU, "Sugar", "Food", "Piece", "12345", 11.11m, 0m)]);
            Guid Version() => web.Read().Version;
            Assert.NotNull(web.UpdateAccount(new(Version(), "create", "Customer", "customer")));
            Assert.NotNull(web.UpdateAccount(new(Version(), "create", "Supplier", "supplier")));
            Assert.NotNull(web.UpdateAccount(new(Version(), "setLimit", AccountId: 1, CreditLimit: 9.11m)));
            var posting = new FinancialPostingService(factory, TestManager.Instance);
            var sales = new SalesService(factory, NullLogger<SalesService>.Instance, TestManager.Instance);
            var history = new SalesHistoryService(factory, TestManager.Instance);
            var warehouse = await db.Warehouses.Where(w => w.IsDefault).Select(w => w.Id).SingleAsync();
            var cash = await MethodIdAsync(db, "CASH");
            var credit = await MethodIdAsync(db, "CREDIT");
            var item = new CartItemDto(product.Id, unit.Id, product.SKU, product.Name, "Piece", 1m, 11.11m);
            var order = new PostSaleRequest([item], credit, 2m, customer.Id);
            Assert.Equal("CASH_SESSION_REQUIRED", (await sales.PostSaleAsync(order)).ErrorCode);
            var shift = await posting.OpenSessionAsync(100m);
            Assert.NotNull(web.UpdateCash(new(Version(), "open", 100m)));
            await using (var ctx = factory.CreateDbContext())
                await new PhaseOneWorkflow(ctx, 1).ReceivePurchaseAsync(supplier.Id, warehouse,
                    [new(product.Id, unit.Id, 10m, 8m)], Guid.NewGuid(), cashPaid: 30m);
            Assert.NotNull(web.Receive(new(Version(), 2, "P1", [new(product.SKU, 10, 8m)], 30m)));

            async Task Check(decimal expectedCash, decimal debt, decimal payable, decimal stock)
            {
                var snapshot = web.Read();
                Assert.Equal(expectedCash, snapshot.Shifts.Single().Expected);
                Assert.Equal(debt, snapshot.Accounts.Single(a => a.Id == 1).Balance);
                Assert.Equal(payable, snapshot.Accounts.Single(a => a.Id == 2).Balance);
                Assert.Equal(stock, snapshot.Items.Single().Stock);
                Assert.Equal(expectedCash, 100m + await db.CashTransactions.Where(t => t.CashSessionId == shift)
                    .SumAsync(t => t.Direction == CashDirection.In ? t.Amount : -t.Amount));
                Assert.Equal(debt, await db.CustomerTransactions.SumAsync(t => t.Debit - t.Credit));
                Assert.Equal(payable, await db.SupplierTransactions.OrderByDescending(t => t.Id).Select(t => t.RunningBalance).FirstAsync());
                Assert.Equal(stock, await db.StockBalances.Select(b => b.QuantityBase).SingleAsync());
            }
            await Check(70m, 0m, 50m, 10m);
            foreach (var invalid in new[] { -1m, 2.001m, 11.11m, 12m })
                Assert.Equal("INVALID_DEPOSIT", (await sales.PostSaleAsync(order with { TenderAmount = invalid })).ErrorCode);
            Assert.Equal("CREDIT_LIMIT_EXCEEDED", (await sales.PostSaleAsync(order with { TenderAmount = 1m })).ErrorCode);
            Assert.Empty(await db.SalesInvoices.ToListAsync());
            var sale = await sales.PostSaleAsync(order);
            Assert.True(sale.IsSuccess, sale.Error);
            Assert.NotNull(web.Checkout(new(Version(), [new(product.SKU, 1)], 1, 2m)));
            await Check(72m, 9.11m, 50m, 9m);
            await posting.CollectCustomerPaymentAsync(new(customer.Id, cash, 3m, Guid.NewGuid()));
            Assert.NotNull(web.UpdateAccount(new(Version(), "payment", AccountId: 1, Reference: "#1", Amount: 3m)));
            await Check(75m, 6.11m, 50m, 9m);
            var refund = await history.PostReturnAsync(new(sale.Value.InvoiceId, Guid.NewGuid(),
                [new(unit.Id, 1m, true)], 11.11m, 6.11m));
            Assert.True(refund.IsSuccess, refund.Error);
            Assert.NotNull(web.ReturnSale(new(Version(), 1, [new(product.SKU, 1)], true)));
            await Check(70m, 0m, 50m, 10m);
            var cashSale = await sales.PostSaleAsync(new([item], cash, 11.11m));
            Assert.True(cashSale.IsSuccess, cashSale.Error);
            Assert.NotNull(web.Checkout(new(Version(), [new(product.SKU, 1)])));
            await Check(81.11m, 0m, 50m, 9m);
            Assert.True((await history.PostReturnAsync(new(cashSale.Value.InvoiceId, Guid.NewGuid(),
                [new(unit.Id, 1m, false)], 11.11m, 0m))).IsSuccess);
            Assert.NotNull(web.ReturnSale(new(Version(), 2, [new(product.SKU, 1)], false)));
            await Check(70m, 0m, 50m, 9m);
            await posting.PaySupplierAsync(new(supplier.Id, cash, 10m, Guid.NewGuid()));
            Assert.NotNull(web.UpdateAccount(new(Version(), "payment", AccountId: 2, Reference: "P1", Amount: 10m)));
            await Check(60m, 0m, 40m, 9m);
            await posting.PostExpenseAsync(new(await db.ExpenseCategories.Select(c => c.Id).FirstAsync(), 3m, "Delivery", Guid.NewGuid()));
            Assert.NotNull(web.UpdateCash(new(Version(), "expense", 3m, "Delivery")));
            web = new global::StoreManagement.Application.DemoStore(web.Read());
            await Check(57m, 0m, 40m, 9m);
            Assert.Equal(0m, await posting.CloseSessionAsync(shift, 57m));
            Assert.Equal(0m, web.UpdateCash(new(Version(), "close", 57m))!.Shifts.Single().Difference);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [SqlServerFact]
    public async Task CartonsReturnsAndWriteOffsReconcileWithSupplierAndDrawer()
    {
        var factory = CreateSqlOptions(TemporaryConnectionString());
        await using var db = factory.CreateDbContext();
        try
        {
            await db.Database.MigrateAsync();
            var product = new Product("LOT-01", "Milk", await db.Categories.FirstAsync(), await db.Units.SingleAsync(u => u.Code == "PCS"));
            var supplier = new Supplier("LOT-SUP","Vendor");
            db.AddRange(product,supplier);
            await db.SaveChangesAsync();
            var posting = new FinancialPostingService(factory,TestManager.Instance);
            var shift = await posting.OpenSessionAsync(500m);
            var warehouse = await db.Warehouses.SingleAsync(w => w.IsDefault);
            var service = new LotService(factory, TestManager.Instance);
            var workflow = new PhaseOneWorkflow(db);
            var input = new PurchaseReceiptLine(product.Id,product.ProductUnits.Single().Id,2,120,12,"Milk-A",DateTime.Today.AddDays(12));
            var op = Guid.NewGuid();
            await workflow.ReceivePurchaseAsync(supplier.Id,warehouse.Id,[input],op,cashPaid:180);
            await workflow.ReceivePurchaseAsync(supplier.Id,warehouse.Id,[input],op,cashPaid:180);
            var lot = Assert.Single(await service.ReadAsync());
            Assert.True(lot.Alert);
            Assert.Equal(24,lot.Available);
            Assert.Equal(60,lot.Due);
            await Assert.ThrowsAsync<ArgumentException>(()=>service.PostAsync(lot,1,null,""));
            await service.PostAsync(lot,12,null,"");
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.PostAsync(lot,12,null,""));
            lot = Assert.Single(await service.ReadAsync());
            Assert.Equal(0,lot.Due);
            await service.PostAsync(lot,2,StockAdjustmentReason.Damage,"Broken");
            Assert.Equal(10,Assert.Single(await service.ReadAsync()).Available);
            Assert.Equal(1,await db.PurchaseReturns.CountAsync());
            Assert.Equal(1,await db.StockAdjustmentDocuments.CountAsync());
            var report = new BusinessReportService(factory, TestManager.Instance);
            var earnings = await report.EarningsAsync(DateTime.Today,DateTime.Today);
            Assert.Equal(20,earnings.WriteOffs);
            Assert.Equal(-20,earnings.Net);
            Assert.Empty(await report.OpenInvoicesAsync(true));
            var sale = new SalesService(factory, NullLogger<SalesService>.Instance, TestManager.Instance);
            var unit = product.ProductUnits.Single();
            var item = new CartItemDto(product.Id,unit.Id,product.SKU,product.Name,"Piece",1m,15m);
            var order = new PostSaleRequest([item],await MethodIdAsync(db,"CASH"),15m);
            var posted = await sale.PostSaleAsync(order);
            Assert.True(posted.IsSuccess);
            Assert.Equal(9, Assert.Single(await service.ReadAsync()).Available);
            var history = new SalesHistoryService(factory,TestManager.Instance);
            Assert.True((await history.PostReturnAsync(new(posted.Value.InvoiceId,Guid.NewGuid(),
                [new(unit.Id,1m,true)],15m,0m))).IsSuccess);
            Assert.Equal(10, Assert.Single(await service.ReadAsync()).Available);
            // Simulate a batch aging past its date without modifying the computer clock.
            await db.PurchaseInvoiceLines.ExecuteUpdateAsync(u=>u.SetProperty(l=>l.ExpiryDate,DateTime.Today.AddDays(-1)));
            Assert.Equal("INSUFFICIENT_STOCK",(await sale.PostSaleAsync(order)).ErrorCode);
            Assert.Equal(0,await posting.CloseSessionAsync(shift,380m));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [Fact]
    public void PartialWeightRefundUsesSoldPriceAndReconcilesLastCent()
    {
        var line = new ReturnableInvoiceLine(1,"Rice","kg",0.25m,0m,20.06m,5.02m,0m);
        Assert.Equal(3.01m,line.RefundFor(0.15m));
        Assert.Equal(2.01m,(line with {AlreadyReturned=0.15m,Refunded=3.01m}).RefundFor(0.10m));
    }

    [SqlServerFact]
    public async Task KilogramsReconcileWithPartialRefundsAndDrawer()
    {
        var factory = CreateSqlOptions(TemporaryConnectionString());
        await using var db = factory.CreateDbContext();
        try
        {
            await db.Database.MigrateAsync();
            var product = new Product("PROMO", "Tea", await db.Categories.FirstAsync(), await db.Units.SingleAsync(u => u.Code == "KG"));
            var unit = product.ProductUnits.Single();
            unit.SetDefaultPrices(10m,19.98m);
            var supplier = new Supplier("PROMO-SUP","Vendor");
            db.AddRange(product,supplier);
            await db.SaveChangesAsync();
            var posting = new FinancialPostingService(factory,TestManager.Instance);
            var shift = await posting.OpenSessionAsync(500m);
            var warehouse = await db.Warehouses.SingleAsync(w => w.IsDefault);
            await new PhaseOneWorkflow(db).ReceivePurchaseAsync(supplier.Id,warehouse.Id,
                [new PurchaseReceiptLine(product.Id,unit.Id,2.75m,10)],Guid.NewGuid(),cashPaid:0);
            var products = new ProductService(factory,NullLogger<ProductService>.Instance,TestManager.Instance);
            var lookup = (await products.FindByBarcodeOrSkuAsync("PROMO")).Value!;
            Assert.Equal(3,lookup.Scale);
            var item = new CartItemDto(product.Id,unit.Id,product.SKU,product.Name,"kg",0.25m,19.98m);
            var sales = new SalesService(factory,NullLogger<SalesService>.Instance,TestManager.Instance);
            var order = new PostSaleRequest([item],await MethodIdAsync(db,"CASH"),5);
            var posted = await sales.PostSaleAsync(order);
            Assert.True(posted.IsSuccess,posted.Error);
            Assert.Equal(5m,await db.SalesPayments.SumAsync(p=>p.Amount));
            var history = new SalesHistoryService(factory,TestManager.Instance);
            for(var i=0;i<2;i++)
            {
                var result = await history.PostReturnAsync(new(posted.Value.InvoiceId,Guid.NewGuid(),
                    [new(unit.Id,0.125m,true)],2.50m,0,2.50m));
                Assert.True(result.IsSuccess,result.Error);
            }
            Assert.Equal(0,await posting.CloseSessionAsync(shift,500m));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [SqlServerFact]
    public async Task VolumeOfferBarcodeAndSplitPaymentsReconcile()
    {
        var factory = CreateSqlOptions(TemporaryConnectionString());
        await using var db = factory.CreateDbContext();
        try
        {
            await db.Database.MigrateAsync();
            var product = new Product("PROMO", "Tea", await db.Categories.FirstAsync(), await db.Units.SingleAsync(u => u.Code == "PCS"));
            var unit = product.ProductUnits.Single();
            unit.SetDefaultPrices(10m,20m);
            var supplier = new Supplier("PROMO-SUP","Vendor");
            db.AddRange(product,supplier);
            await db.SaveChangesAsync();
            var posting = new FinancialPostingService(factory,TestManager.Instance);
            var shift = await posting.OpenSessionAsync(500m);
            var warehouse = await db.Warehouses.SingleAsync(w => w.IsDefault);
            await new PhaseOneWorkflow(db).ReceivePurchaseAsync(supplier.Id,warehouse.Id,
                [new PurchaseReceiptLine(product.Id,unit.Id,10,10)],Guid.NewGuid(),cashPaid:0);
            var products = new ProductService(factory,NullLogger<ProductService>.Instance,TestManager.Instance);
            var original = await products.OfferAsync(product.Id);
            var plan = new SellingPlan(15,3,10,SellingPlan.Today.AddDays(1));
            await products.SaveOfferAsync(original,plan,["01234567"]);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => products.SaveOfferAsync(original,plan,[]));
            var read = await products.OfferAsync(product.Id);
            Assert.Equal(plan,read.Plan);
            var found = (await products.FindByBarcodeOrSkuAsync("01234567")).Value!;
            Assert.Equal(product.Id,found.Id);
            var item = new CartItemDto(product.Id,unit.Id,product.SKU,product.Name,"Piece",1,20){Retail=20,Plan=found.Plan};
            var cart = new CartService();
            cart.AddOrIncrement(item);
            Assert.Equal(18,cart.GrandTotal);
            cart.UpdateQuantity(unit.Id,3);
            Assert.Equal(45,cart.GrandTotal);
            var sale = new SalesService(factory,NullLogger<SalesService>.Instance,TestManager.Instance);
            var order = new PostSaleRequest(cart.Items,await MethodIdAsync(db,"CASH"),45,CardPart:30);
            Assert.Equal("INVALID_SPLIT",(await sale.PostSaleAsync(order with { CardPart=45 })).ErrorCode);
            var posted = await sale.PostSaleAsync(order);
            Assert.True(posted.IsSuccess,posted.Error);
            Assert.Equal(2,await db.SalesPayments.CountAsync());
            Assert.Equal(45,await db.SalesPayments.SumAsync(p => p.Amount));
            var history = new SalesHistoryService(factory,TestManager.Instance);
            var id=posted.Value.InvoiceId;
            Assert.Equal(15,(await history.GetReturnsAsync(id)).RemainingCash);
            foreach(var quantity in new[]{1,2})
            {
                var result = await history.PostReturnAsync(new(id,Guid.NewGuid(),[new(unit.Id,quantity,true)],
                    quantity*15m,0,quantity==1 ? 15 : 0));
                Assert.True(result.IsSuccess,result.Error);
            }
            Assert.Equal(0,await posting.CloseSessionAsync(shift,500m));
            await products.SaveOfferAsync(read,new(),[]);
            Assert.Empty((await products.OfferAsync(product.Id)).Aliases);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [SqlServerFact]
    public async Task TransfersPreserveLotsAndPeriodCloseKeepsTaxAndCreditHistory()
    {
        var factory = CreateSqlOptions(TemporaryConnectionString());
        await using var db = factory.CreateDbContext();
        try
        {
            await db.Database.MigrateAsync();
            var user=new AuthorizationService(factory);
            var key=Guid.NewGuid().ToString();
            var cashier=Guid.NewGuid().ToString();
            await user.SetupAsync(key,cashier);
            Assert.Equal(LoginResult.Success,await user.LoginAsync("admin",key));
            var service=new ControlService(factory,user);
            var other=new AuthorizationService(factory);
            Assert.Equal(LoginResult.Success,await other.LoginAsync("cashier",cashier));
            await service.RulesAsync(other.CurrentUserId,["sale"],0);
            await Assert.ThrowsAsync<UnauthorizedActionException>(()=>other.EnsureCurrentAsync(AppRole.Cashier,"PostSaleAsync"));
            await Assert.ThrowsAsync<UnauthorizedActionException>(()=>new ControlService(factory,other).ReadAsync());
            async Task<long> Revision()=> (await service.ReadAsync()).Revision;
            await service.RulesAsync(other.CurrentUserId,[],await Revision());
            await other.EnsureCurrentAsync(AppRole.Cashier,"PostSaleAsync");
            await service.ProfileAsync(new("Super",10),await Revision());
            await service.AddAsync("Back",await Revision());
            var sites=(await service.ReadAsync()).Warehouses;
            var main=sites.First().Id;
            var back=sites.Single(w=>w.Name=="Back").Id;
            var product=new Product("TR-01","Tea",await db.Categories.FirstAsync(),await db.Units.SingleAsync(u=>u.Code=="PCS"));
            var unit=product.ProductUnits.Single();
            unit.SetDefaultPrices(10,22);
            var supplier=new Supplier("TR-SUP","Factory");
            db.AddRange(product,supplier);
            await db.SaveChangesAsync();
            await new PhaseOneWorkflow(db).ReceivePurchaseAsync(supplier.Id,main,
                [new PurchaseReceiptLine(product.Id,unit.Id,10,10,1,"ABC",DateTime.Today.AddDays(7))],Guid.NewGuid(),cashPaid:0);
            var original=Assert.Single(await service.LotsAsync(main));
            var revision=await Revision();
            await service.TransferAsync(main,back,original,4,revision);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.TransferAsync(main,back,original,4,revision));
            var lot=Assert.Single(await service.LotsAsync(back));
            Assert.Equal(4,lot.Available);
            Assert.Equal(original.Expiry,lot.Expiry);
            Assert.Equal("ABC",lot.Batch);
            await service.TransferAsync(back,main,lot,3,await Revision());
            Assert.Equal(9,Assert.Single(await service.LotsAsync(main)).Available);
            Assert.Equal(1,Assert.Single(await service.LotsAsync(back)).Available);
            Assert.Equal(10,await db.StockBalances.SumAsync(b=>b.QuantityBase));
            var posting=new FinancialPostingService(factory,user);
            var shift=await posting.OpenSessionAsync(100);
            var sale=new SalesService(factory,NullLogger<SalesService>.Instance,user);
            var item=new CartItemDto(product.Id,unit.Id,product.SKU,product.Name,"PCS",1,22);
            var posted=await sale.PostSaleAsync(new([item],await MethodIdAsync(db,"CASH"),22));
            Assert.True(posted.IsSuccess,posted.Error);
            await Assert.ThrowsAsync<InvalidOperationException>(async ()=>await service.CloseAsync(await Revision()));
            await posting.CloseSessionAsync(shift,122);
            await service.CloseAsync(await Revision());
            var end=Assert.Single((await service.ReadAsync()).Periods);
            Assert.Equal(22,end.NetSales);
            Assert.Equal(2,end.Tax);
            var report=new BusinessReportService(factory,user);
            var profit=await report.EarningsAsync(DateTime.Today.AddDays(-1),DateTime.Today.AddDays(1));
            Assert.Equal(2,profit.IncludedTax);
            Assert.Equal(10,profit.Net);
            Assert.Equal(100,Assert.Single(end.Balances).Balance);
            await service.ProfileAsync(new("Other",0),await Revision());
            var print=await sale.GetSaleDetailsAsync(posted.Value.InvoiceId);
            Assert.Equal("Super",print.Value.Profile?.Name);
            shift=await posting.OpenSessionAsync(122);
            var refund=await new SalesHistoryService(factory,user).PostReturnAsync(new(posted.Value.InvoiceId,Guid.NewGuid(),
                [new(unit.Id,1,true)],22,0));
            Assert.True(refund.IsSuccess,refund.Error);
            await posting.CloseSessionAsync(shift,100);
            await service.CloseAsync(await Revision());
            var periods=(await service.ReadAsync()).Periods;
            Assert.Equal(-2,periods[0].Tax);
            Assert.Equal(0,(await report.EarningsAsync(DateTime.Today.AddDays(-1),DateTime.Today.AddDays(1))).IncludedTax);
            Assert.Equal(22,periods[1].NetSales);
        }
        finally {await db.Database.EnsureDeletedAsync();}
    }

    private static Task<long> MethodIdAsync(StoreDbContext db, string code) =>
        db.PaymentMethods.Where(m => m.Code == code).Select(m => m.Id).SingleAsync();

    private static string TemporaryConnectionString() =>
        new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(SqlServerFactAttribute.Variable))
        {
            InitialCatalog = $"SystemStoreFinancialTests_{Guid.NewGuid():N}",
            AttachDBFilename = string.Empty
        }.ConnectionString;

    private static OptionsFactory CreateSqlOptions(string connectionString) =>
        new(new DbContextOptionsBuilder<StoreDbContext>().UseSqlServer(connectionString).Options);

    private sealed class OptionsFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
    }

    private sealed class FailSecondSave : SaveChangesInterceptor
    {
        private int _saveCount;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (++_saveCount == 2)
                throw new InvalidOperationException("Simulated failure before writing the ledger and drawer.");
            return ValueTask.FromResult(result);
        }
    }
}

internal sealed class SqlServerFactAttribute : FactAttribute
{
    public const string Variable = "STOREMANAGEMENT_TEST_SQLSERVER";

    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
            Skip = $"Set {Variable} to a SQL Server test connection with database creation permissions.";
    }
}
