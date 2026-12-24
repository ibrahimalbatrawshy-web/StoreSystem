using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Audit;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Catalog;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Domain.Sales;
using StoreManagement.Domain.Security;

namespace StoreManagement.Infrastructure.Persistence;

public sealed class StoreDbContext(DbContextOptions<StoreDbContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductUnit> ProductUnits => Set<ProductUnit>();
    public DbSet<ProductBarcode> ProductBarcodes => Set<ProductBarcode>();
    public DbSet<PriceType> PriceTypes => Set<PriceType>();
    public DbSet<ProductUnitPrice> ProductUnitPrices => Set<ProductUnitPrice>();
    public DbSet<DiscountRule> DiscountRules => Set<DiscountRule>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<StockBalance> StockBalances => Set<StockBalance>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<StockAdjustmentDocument> StockAdjustmentDocuments => Set<StockAdjustmentDocument>();
    public DbSet<StockAdjustmentLine> StockAdjustmentLines => Set<StockAdjustmentLine>();
    public DbSet<StockCountDocument> StockCountDocuments => Set<StockCountDocument>();
    public DbSet<StockCountLine> StockCountLines => Set<StockCountLine>();
    public DbSet<SupplierType> SupplierTypes => Set<SupplierType>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<PurchaseInvoice> PurchaseInvoices => Set<PurchaseInvoice>();

    // Pre-aggregate before joining to avoid nested SUMs in SQL Server dashboards.
    public IQueryable<PurchaseDue> SupplierDues() =>
        from i in PurchaseInvoices
        where i.Status == PurchaseDocumentStatus.Posted
        join r in (from doc in PurchaseReturns
                   where doc.Status == PurchaseDocumentStatus.Posted
                   group doc by doc.OriginalPurchaseInvoiceId into g
                   select new { Id = g.Key, Total = (decimal?)g.Sum(x => x.GrandTotal) })
            on (long?)i.Id equals r.Id into credits
        from c in credits.DefaultIfEmpty()
        let net = i.GrandTotal - (c.Total ?? 0)
        select new PurchaseDue { Id = i.Id, SupplierId = i.SupplierId, InvoiceNumber = i.InvoiceNumber,
            InvoiceDateUtc = i.InvoiceDateUtc, DueDateUtc = i.DueDateUtc, GrandTotal = net, PaidTotal = i.PaidTotal };

    public sealed class PurchaseDue
    {
        public long Id { get; init; }
        public long SupplierId { get; init; }
        public string InvoiceNumber { get; init; } = "";
        public DateTime InvoiceDateUtc { get; init; }
        public DateTime? DueDateUtc { get; init; }
        public decimal GrandTotal { get; init; }
        public decimal PaidTotal { get; init; }
    }
    public DbSet<PurchaseInvoiceLine> PurchaseInvoiceLines => Set<PurchaseInvoiceLine>();
    public DbSet<PurchaseReturn> PurchaseReturns => Set<PurchaseReturn>();
    public DbSet<PurchaseReturnLine> PurchaseReturnLines => Set<PurchaseReturnLine>();
    public DbSet<SupplierPayment> SupplierPayments => Set<SupplierPayment>();
    public DbSet<SupplierPaymentAllocation> SupplierPaymentAllocations => Set<SupplierPaymentAllocation>();
    public DbSet<SupplierTransaction> SupplierTransactions => Set<SupplierTransaction>();
    public DbSet<SalesInvoice> SalesInvoices => Set<SalesInvoice>();
    public DbSet<SalesInvoiceLine> SalesInvoiceLines => Set<SalesInvoiceLine>();
    public DbSet<SalesReturn> SalesReturns => Set<SalesReturn>();
    public DbSet<SalesReturnLine> SalesReturnLines => Set<SalesReturnLine>();
    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();
    public DbSet<SalesPayment> SalesPayments => Set<SalesPayment>();
    public DbSet<HeldSale> HeldSales => Set<HeldSale>();
    public DbSet<CustomerType> CustomerTypes => Set<CustomerType>();
    public DbSet<CreditTerms> CreditTerms => Set<CreditTerms>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CreditPeriod> CreditPeriods => Set<CreditPeriod>();
    public DbSet<CustomerPayment> CustomerPayments => Set<CustomerPayment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<CustomerTransaction> CustomerTransactions => Set<CustomerTransaction>();
    public DbSet<CashRegister> CashRegisters => Set<CashRegister>();
    public DbSet<CashSession> CashSessions => Set<CashSession>();
    public DbSet<CashTransaction> CashTransactions => Set<CashTransaction>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StoreDbContext).Assembly);
        CatalogSeedData.Configure(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }
}
