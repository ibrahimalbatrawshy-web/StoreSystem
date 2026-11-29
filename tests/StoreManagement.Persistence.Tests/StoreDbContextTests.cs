using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using StoreManagement.Domain.Audit;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Catalog;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Domain.Sales;
using StoreManagement.Domain.Security;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Infrastructure.Persistence.Migrations;
using Xunit;

namespace StoreManagement.Persistence.Tests;

public sealed class StoreDbContextTests
{
    [Fact]
    public void Model_contains_all_database_aggregates()
    {
        using var context = new StoreDbContextFixture().CreateContext();

        var entityTypes = context.Model.GetEntityTypes().ToDictionary(x => x.ClrType);
        var expectedTypes = new[]
        {
            typeof(Category), typeof(Brand), typeof(Unit), typeof(Product), typeof(ProductUnit),
            typeof(ProductBarcode), typeof(PriceType), typeof(ProductUnitPrice), typeof(DiscountRule),
            typeof(Warehouse), typeof(StockBalance), typeof(StockMovement), typeof(StockAdjustmentDocument),
            typeof(StockAdjustmentLine), typeof(StockCountDocument), typeof(StockCountLine), typeof(SupplierType),
            typeof(Supplier), typeof(PurchaseInvoice), typeof(PurchaseInvoiceLine), typeof(PurchaseReturn),
            typeof(PurchaseReturnLine), typeof(SupplierPayment), typeof(SupplierPaymentAllocation),
            typeof(SupplierTransaction), typeof(SalesInvoice), typeof(SalesInvoiceLine), typeof(SalesReturn),
            typeof(SalesReturnLine), typeof(PaymentMethod), typeof(SalesPayment), typeof(HeldSale),
            typeof(CustomerType), typeof(CreditTerms), typeof(Customer), typeof(CreditPeriod),
            typeof(CustomerPayment), typeof(PaymentAllocation), typeof(CustomerTransaction),
            typeof(CashRegister), typeof(CashSession), typeof(CashTransaction), typeof(ExpenseCategory),
            typeof(Expense), typeof(User), typeof(Role), typeof(Permission), typeof(UserRole),
            typeof(RolePermission), typeof(AuditEntry)
        };

        Assert.All(expectedTypes, type => Assert.Contains(type, entityTypes.Keys));
        Assert.Equal("Products", entityTypes[typeof(Product)].GetTableName());
        Assert.Equal("Customers", entityTypes[typeof(Customer)].GetTableName());
        Assert.Equal("Catalog", entityTypes[typeof(Product)].GetSchema());
        Assert.Equal("Inventory", entityTypes[typeof(Warehouse)].GetSchema());
        Assert.Equal("Purchasing", entityTypes[typeof(PurchaseInvoice)].GetSchema());
        Assert.Equal("Sales", entityTypes[typeof(SalesInvoice)].GetSchema());
        Assert.Equal("Customers", entityTypes[typeof(Customer)].GetSchema());
        Assert.Equal("Cash", entityTypes[typeof(CashSession)].GetSchema());
        Assert.Equal("Security", entityTypes[typeof(User)].GetSchema());
        Assert.Equal("Audit", entityTypes[typeof(AuditEntry)].GetSchema());
        Assert.Equal(expectedTypes.Length, entityTypes.Count);
    }

    [Fact]
    public void Model_contains_required_indexes_and_relationships()
    {
        using var context = new StoreDbContextFixture().CreateContext();
        var product = context.Model.FindEntityType(typeof(Product))!;
        var category = context.Model.FindEntityType(typeof(Category))!;

        Assert.Contains(product.GetIndexes(), index => index.IsUnique && index.Properties.Any(x => x.Name == nameof(Product.SKU)));
        Assert.Contains(category.GetIndexes(), index => index.IsUnique && index.Properties.Any(x => x.Name == nameof(Category.Code)));
        Assert.Contains(product.GetForeignKeys(), foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(Category));
    }

    [Fact]
    public void Purchase_and_sales_models_preserve_posting_snapshots()
    {
        using var context = new StoreDbContextFixture().CreateContext();
        var purchaseLine = context.Model.FindEntityType(typeof(PurchaseInvoiceLine))!;
        var salesLine = context.Model.FindEntityType(typeof(SalesInvoiceLine))!;
        var stockBalance = context.Model.FindEntityType(typeof(StockBalance))!;

        Assert.Contains(purchaseLine.GetProperties(), property => property.Name == nameof(PurchaseInvoiceLine.ConversionToBaseSnapshot));
        Assert.Contains(purchaseLine.GetProperties(), property => property.Name == nameof(PurchaseInvoiceLine.BatchNumber));
        Assert.Contains(salesLine.GetProperties(), property => property.Name == nameof(SalesInvoiceLine.CostAtSale));
        Assert.Contains(salesLine.GetProperties(), property => property.Name == nameof(SalesInvoiceLine.ProductNameSnapshot));
        Assert.Equal(2, stockBalance.FindPrimaryKey()!.Properties.Count);
    }

    [Fact]
    public void Model_contains_reference_seed_data()
    {
        using var context = new StoreDbContextFixture().CreateInitializedContext();

        var model = context.GetService<IDesignTimeModel>().Model;

        Assert.Equal(2, model.FindEntityType(typeof(CustomerType))!.GetSeedData().Count());
        Assert.Equal(2, model.FindEntityType(typeof(CreditTerms))!.GetSeedData().Count());
        Assert.Single(model.FindEntityType(typeof(Customer))!.GetSeedData());
        Assert.Single(model.FindEntityType(typeof(Warehouse))!.GetSeedData());
        Assert.Equal(3, model.FindEntityType(typeof(Unit))!.GetSeedData().Count());
        Assert.Equal(3, model.FindEntityType(typeof(PaymentMethod))!.GetSeedData().Count());
    }

    [Fact]
    public void Catalog_entity_can_be_saved_and_loaded()
    {
        using var context = new StoreDbContextFixture().CreateInitializedContext();
        var category = new Category("TEST-CATEGORY", "Test category");

        context.Categories.Add(category);
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var saved = context.Categories.Single(x => x.Code == "TEST-CATEGORY");
        Assert.Equal("Test category", saved.Name);
        Assert.True(saved.Id > 0);
    }

    [Fact]
    public void Customer_can_be_saved_with_reference_data()
    {
        using var context = new StoreDbContextFixture().CreateInitializedContext();
        var customerType = new CustomerType("TEST-TYPE", "Test type");
        var customer = new Customer("TEST-CUSTOMER", "Test customer", customerType);

        context.Add(customerType);
        context.Add(customer);
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var saved = context.Customers.Single(x => x.CustomerCode == "TEST-CUSTOMER");
        Assert.Equal(customerType.Id, saved.CustomerTypeId);
        Assert.Null(saved.CreditTermsId);
    }

    [Fact]
    public void Migrations_include_all_database_areas()
    {
        var migrations = typeof(StoreDbContext).Assembly
            .GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && type.BaseType == typeof(Migration))
            .Select(type => type.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains(nameof(CatalogInitial), migrations);
        Assert.Contains(nameof(InventoryPurchasingInitial), migrations);
        Assert.Contains(nameof(SalesPosInitial), migrations);
        Assert.Contains(nameof(CustomersCreditInitial), migrations);
        Assert.Contains(nameof(OrganizeTablesBySchema), migrations);
        Assert.Contains(nameof(CashExpensesInitial), migrations);
        Assert.Contains(nameof(SecurityAuditInitial), migrations);
        Assert.Contains(nameof(CompleteDatabaseSchema), migrations);
    }
}
