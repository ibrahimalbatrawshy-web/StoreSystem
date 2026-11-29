using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Catalog;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Domain.Sales;
using StoreManagement.Infrastructure.Persistence;
using Xunit;

namespace StoreManagement.Persistence.Tests;

public sealed class PhaseOneWorkflowSqlServerTests
{
    [Fact]
    public async Task Purchase_to_stock_to_sale_workflow_persists_all_effects_in_LocalDb()
    {
        var databaseName = $"StoreManagementPhaseOneTests_{Guid.NewGuid():N}";
        var connectionString = $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;";
        var options = new DbContextOptionsBuilder<StoreDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        await using var context = new StoreDbContext(options);
        try
        {
            await context.Database.MigrateAsync();
            var data = await CreateReferenceDataAsync(context);
            var workflow = new PhaseOneWorkflow(context);

            var purchase = await workflow.ReceivePurchaseAsync(
                data.SupplierId,
                data.WarehouseId,
                data.ProductId,
                data.ProductUnitId,
                quantity: 10m,
                unitCost: 4m);

            var sale = await workflow.PostSaleAsync(
                data.WarehouseId,
                data.ProductId,
                data.ProductUnitId,
                data.PriceTypeId,
                quantity: 3m,
                unitPrice: 7m,
                data.PaymentMethodId,
                paymentAmount: 21m,
                customerId: data.CustomerId);

            var balance = await context.StockBalances.SingleAsync(x => x.WarehouseId == data.WarehouseId && x.ProductId == data.ProductId);
            var movements = await context.StockMovements
                .Where(x => x.ProductId == data.ProductId)
                .OrderBy(x => x.Id)
                .ToListAsync();
            var customerTransactions = await context.CustomerTransactions
                .Where(x => x.CustomerId == data.CustomerId)
                .OrderBy(x => x.Id)
                .ToListAsync();
            var supplierTransactions = await context.SupplierTransactions
                .Where(x => x.SupplierId == data.SupplierId)
                .ToListAsync();

            Assert.Equal(40m, purchase.Total);
            Assert.Equal(21m, sale.Total);
            Assert.Equal(7m, balance.QuantityBase);
            Assert.Collection(movements, _ => { }, _ => { });
            Assert.Equal(10m, movements[0].QuantityBase);
            Assert.Equal(-3m, movements[1].QuantityBase);
            Assert.Collection(customerTransactions, _ => { }, _ => { });
            Assert.Single(supplierTransactions);
            Assert.Equal(sale.InvoiceId, customerTransactions[0].ReferenceId);
            Assert.Equal(purchase.InvoiceId, supplierTransactions[0].DocumentId);
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
    }

    private static async Task<WorkflowReferenceData> CreateReferenceDataAsync(StoreDbContext context)
    {
        var category = new Category("WF-CATEGORY", "Workflow category");
        var unit = new Unit("WF-PCS", "Workflow piece", UnitKind.Count);
        var product = new Product("WF-SKU", "Workflow product", category, unit);
        var productUnit = product.ProductUnits.Single();
        var supplier = new Supplier("WF-SUPPLIER", "Workflow supplier");
        var warehouse = new Warehouse("WF-WAREHOUSE", "Workflow warehouse");
        var customerType = new CustomerType("WF-TYPE", "Workflow customer type");
        var customer = new Customer("WF-CUSTOMER", "Workflow customer", customerType);

        context.AddRange(category, unit, product, supplier, warehouse, customerType, customer);
        await context.SaveChangesAsync();

        var priceTypeId = await context.PriceTypes.Where(x => x.Code == "RETAIL").Select(x => x.Id).SingleAsync();
        var paymentMethodId = await context.PaymentMethods.Where(x => x.Code == "CASH").Select(x => x.Id).SingleAsync();
        return new WorkflowReferenceData(supplier.Id, warehouse.Id, product.Id, productUnit.Id, customer.Id, priceTypeId, paymentMethodId);
    }

    private sealed record WorkflowReferenceData(
        long SupplierId,
        long WarehouseId,
        long ProductId,
        long ProductUnitId,
        long CustomerId,
        long PriceTypeId,
        long PaymentMethodId);
}
