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
using StoreManagement.Persistence.Application.Services;
using Xunit;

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
        var service = new FinancialPostingService(factory);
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
            Assert.Equal(0m, await new FinancialPostingService(CreateSqlOptions(db.Database.GetConnectionString()!))
                .CloseSessionAsync(shift.Id, 175m));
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

            var posting = new FinancialPostingService(factory);
            var sales = new SalesService(factory, NullLogger<SalesService>.Instance);
            var shiftId = await posting.OpenSessionAsync(100m);
            var items = new[] { new CartItemDto(product.Id, unit.Id, product.SKU, product.Name, "Piece", 1m, 20m) };
            var cashSale = await sales.PostSaleAsync(new PostSaleRequest([items[0] with { Quantity = 2m }], cashId, 40m));
            Assert.True(cashSale.IsSuccess, cashSale.Error);
            var cardSale = await sales.PostSaleAsync(new PostSaleRequest(items, cardId, 20m));
            Assert.True(cardSale.IsSuccess, cardSale.Error);
            var creditSale = await sales.PostSaleAsync(new PostSaleRequest(items, creditId, 0m, customer.Id));
            Assert.True(creditSale.IsSuccess, creditSale.Error);

            var customerPayment = new AccountPaymentRequest(customer.Id, cashId, 12m, Guid.NewGuid());
            var failingOptions = new DbContextOptionsBuilder<StoreDbContext>()
                .UseSqlServer(connectionString).AddInterceptors(new FailSecondSave()).Options;
            var failingPosting = new FinancialPostingService(new OptionsFactory(failingOptions));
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

            var history = new SalesHistoryService(factory);
            var oldInvoice = cashSale.Value;
            var fromSearch = Assert.Single(await history.SearchAsync(oldInvoice.InvoiceNumber, null, isArabic: false));
            Assert.Equal(oldInvoice.InvoiceId, fromSearch.Id);
            var replayReceipt = await sales.GetSaleDetailsAsync(oldInvoice.InvoiceId);
            Assert.True(replayReceipt.IsSuccess, replayReceipt.Error);
            Assert.Equal(40m, replayReceipt.Value.Items.Single().LineTotal);
            var cashReturn = new InvoiceReturnRequest(oldInvoice.InvoiceId, Guid.NewGuid(), [new(unit.Id, 1m, true)], 20m);
            Assert.Equal("ReturnMissingShift", (await history.PostReturnAsync(cashReturn)).ErrorCode);
            var secondShift = await posting.OpenSessionAsync(50m);
            Assert.Equal("ReturnPriceChanged",
                (await history.PostReturnAsync(cashReturn with { ExpectedRefund = 19m })).ErrorCode);
            var resalable = await history.PostReturnAsync(cashReturn);
            Assert.True(resalable.IsSuccess, resalable.Error);
            Assert.Equal(resalable.Value.Number, (await history.PostReturnAsync(cashReturn)).Value.Number);
            Assert.Equal(1m, (await history.GetReturnsAsync(oldInvoice.InvoiceId)).Lines.Single().Remaining);
            Assert.Equal("ReturnCashOnly", (await history.PostReturnAsync(cashReturn with
                { InvoiceId = cardSale.Value.InvoiceId, OperationId = Guid.NewGuid() })).ErrorCode);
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
            var report = await new ReportService(factory, NullLogger<ReportService>.Instance).GetDailyReportAsync(DateTime.Now);
            Assert.True(report.IsSuccess, report.Error);
            Assert.Equal(40m, report.Value.TotalReturns);
        }
        finally
        {
            await setup.Database.EnsureDeletedAsync();
        }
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
