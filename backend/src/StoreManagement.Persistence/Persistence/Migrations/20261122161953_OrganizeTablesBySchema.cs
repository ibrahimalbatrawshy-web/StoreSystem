using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StoreManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrganizeTablesBySchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "Catalog");

            migrationBuilder.EnsureSchema(
                name: "Customers");

            migrationBuilder.EnsureSchema(
                name: "Sales");

            migrationBuilder.EnsureSchema(
                name: "Purchasing");

            migrationBuilder.EnsureSchema(
                name: "Inventory");

            migrationBuilder.RenameTable(
                name: "Warehouses",
                newName: "Warehouses",
                newSchema: "Inventory");

            migrationBuilder.RenameTable(
                name: "Units",
                newName: "Units",
                newSchema: "Catalog");

            migrationBuilder.RenameTable(
                name: "SupplierTransactions",
                newName: "SupplierTransactions",
                newSchema: "Purchasing");

            migrationBuilder.RenameTable(
                name: "Suppliers",
                newName: "Suppliers",
                newSchema: "Purchasing");

            migrationBuilder.RenameTable(
                name: "StockMovements",
                newName: "StockMovements",
                newSchema: "Inventory");

            migrationBuilder.RenameTable(
                name: "StockCountLines",
                newName: "StockCountLines",
                newSchema: "Inventory");

            migrationBuilder.RenameTable(
                name: "StockCountDocuments",
                newName: "StockCountDocuments",
                newSchema: "Inventory");

            migrationBuilder.RenameTable(
                name: "StockBalances",
                newName: "StockBalances",
                newSchema: "Inventory");

            migrationBuilder.RenameTable(
                name: "StockAdjustmentLines",
                newName: "StockAdjustmentLines",
                newSchema: "Inventory");

            migrationBuilder.RenameTable(
                name: "StockAdjustmentDocuments",
                newName: "StockAdjustmentDocuments",
                newSchema: "Inventory");

            migrationBuilder.RenameTable(
                name: "SalesReturns",
                newName: "SalesReturns",
                newSchema: "Sales");

            migrationBuilder.RenameTable(
                name: "SalesReturnLines",
                newName: "SalesReturnLines",
                newSchema: "Sales");

            migrationBuilder.RenameTable(
                name: "SalesPayments",
                newName: "SalesPayments",
                newSchema: "Sales");

            migrationBuilder.RenameTable(
                name: "SalesInvoices",
                newName: "SalesInvoices",
                newSchema: "Sales");

            migrationBuilder.RenameTable(
                name: "SalesInvoiceLines",
                newName: "SalesInvoiceLines",
                newSchema: "Sales");

            migrationBuilder.RenameTable(
                name: "PurchaseReturns",
                newName: "PurchaseReturns",
                newSchema: "Purchasing");

            migrationBuilder.RenameTable(
                name: "PurchaseReturnLines",
                newName: "PurchaseReturnLines",
                newSchema: "Purchasing");

            migrationBuilder.RenameTable(
                name: "PurchaseInvoices",
                newName: "PurchaseInvoices",
                newSchema: "Purchasing");

            migrationBuilder.RenameTable(
                name: "PurchaseInvoiceLines",
                newName: "PurchaseInvoiceLines",
                newSchema: "Purchasing");

            migrationBuilder.RenameTable(
                name: "ProductUnits",
                newName: "ProductUnits",
                newSchema: "Catalog");

            migrationBuilder.RenameTable(
                name: "ProductUnitPrices",
                newName: "ProductUnitPrices",
                newSchema: "Catalog");

            migrationBuilder.RenameTable(
                name: "Products",
                newName: "Products",
                newSchema: "Catalog");

            migrationBuilder.RenameTable(
                name: "ProductBarcodes",
                newName: "ProductBarcodes",
                newSchema: "Catalog");

            migrationBuilder.RenameTable(
                name: "PriceTypes",
                newName: "PriceTypes",
                newSchema: "Catalog");

            migrationBuilder.RenameTable(
                name: "PaymentMethods",
                newName: "PaymentMethods",
                newSchema: "Sales");

            migrationBuilder.RenameTable(
                name: "PaymentAllocations",
                newName: "PaymentAllocations",
                newSchema: "Customers");

            migrationBuilder.RenameTable(
                name: "HeldSales",
                newName: "HeldSales",
                newSchema: "Sales");

            migrationBuilder.RenameTable(
                name: "DiscountRules",
                newName: "DiscountRules",
                newSchema: "Catalog");

            migrationBuilder.RenameTable(
                name: "CustomerTypes",
                newName: "CustomerTypes",
                newSchema: "Customers");

            migrationBuilder.RenameTable(
                name: "CustomerTransactions",
                newName: "CustomerTransactions",
                newSchema: "Customers");

            migrationBuilder.RenameTable(
                name: "Customers",
                newName: "Customers",
                newSchema: "Customers");

            migrationBuilder.RenameTable(
                name: "CustomerPayments",
                newName: "CustomerPayments",
                newSchema: "Customers");

            migrationBuilder.RenameTable(
                name: "CreditTerms",
                newName: "CreditTerms",
                newSchema: "Customers");

            migrationBuilder.RenameTable(
                name: "CreditPeriods",
                newName: "CreditPeriods",
                newSchema: "Customers");

            migrationBuilder.RenameTable(
                name: "Categories",
                newName: "Categories",
                newSchema: "Catalog");

            migrationBuilder.RenameTable(
                name: "Brands",
                newName: "Brands",
                newSchema: "Catalog");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "Warehouses",
                schema: "Inventory",
                newName: "Warehouses");

            migrationBuilder.RenameTable(
                name: "Units",
                schema: "Catalog",
                newName: "Units");

            migrationBuilder.RenameTable(
                name: "SupplierTransactions",
                schema: "Purchasing",
                newName: "SupplierTransactions");

            migrationBuilder.RenameTable(
                name: "Suppliers",
                schema: "Purchasing",
                newName: "Suppliers");

            migrationBuilder.RenameTable(
                name: "StockMovements",
                schema: "Inventory",
                newName: "StockMovements");

            migrationBuilder.RenameTable(
                name: "StockCountLines",
                schema: "Inventory",
                newName: "StockCountLines");

            migrationBuilder.RenameTable(
                name: "StockCountDocuments",
                schema: "Inventory",
                newName: "StockCountDocuments");

            migrationBuilder.RenameTable(
                name: "StockBalances",
                schema: "Inventory",
                newName: "StockBalances");

            migrationBuilder.RenameTable(
                name: "StockAdjustmentLines",
                schema: "Inventory",
                newName: "StockAdjustmentLines");

            migrationBuilder.RenameTable(
                name: "StockAdjustmentDocuments",
                schema: "Inventory",
                newName: "StockAdjustmentDocuments");

            migrationBuilder.RenameTable(
                name: "SalesReturns",
                schema: "Sales",
                newName: "SalesReturns");

            migrationBuilder.RenameTable(
                name: "SalesReturnLines",
                schema: "Sales",
                newName: "SalesReturnLines");

            migrationBuilder.RenameTable(
                name: "SalesPayments",
                schema: "Sales",
                newName: "SalesPayments");

            migrationBuilder.RenameTable(
                name: "SalesInvoices",
                schema: "Sales",
                newName: "SalesInvoices");

            migrationBuilder.RenameTable(
                name: "SalesInvoiceLines",
                schema: "Sales",
                newName: "SalesInvoiceLines");

            migrationBuilder.RenameTable(
                name: "PurchaseReturns",
                schema: "Purchasing",
                newName: "PurchaseReturns");

            migrationBuilder.RenameTable(
                name: "PurchaseReturnLines",
                schema: "Purchasing",
                newName: "PurchaseReturnLines");

            migrationBuilder.RenameTable(
                name: "PurchaseInvoices",
                schema: "Purchasing",
                newName: "PurchaseInvoices");

            migrationBuilder.RenameTable(
                name: "PurchaseInvoiceLines",
                schema: "Purchasing",
                newName: "PurchaseInvoiceLines");

            migrationBuilder.RenameTable(
                name: "ProductUnits",
                schema: "Catalog",
                newName: "ProductUnits");

            migrationBuilder.RenameTable(
                name: "ProductUnitPrices",
                schema: "Catalog",
                newName: "ProductUnitPrices");

            migrationBuilder.RenameTable(
                name: "Products",
                schema: "Catalog",
                newName: "Products");

            migrationBuilder.RenameTable(
                name: "ProductBarcodes",
                schema: "Catalog",
                newName: "ProductBarcodes");

            migrationBuilder.RenameTable(
                name: "PriceTypes",
                schema: "Catalog",
                newName: "PriceTypes");

            migrationBuilder.RenameTable(
                name: "PaymentMethods",
                schema: "Sales",
                newName: "PaymentMethods");

            migrationBuilder.RenameTable(
                name: "PaymentAllocations",
                schema: "Customers",
                newName: "PaymentAllocations");

            migrationBuilder.RenameTable(
                name: "HeldSales",
                schema: "Sales",
                newName: "HeldSales");

            migrationBuilder.RenameTable(
                name: "DiscountRules",
                schema: "Catalog",
                newName: "DiscountRules");

            migrationBuilder.RenameTable(
                name: "CustomerTypes",
                schema: "Customers",
                newName: "CustomerTypes");

            migrationBuilder.RenameTable(
                name: "CustomerTransactions",
                schema: "Customers",
                newName: "CustomerTransactions");

            migrationBuilder.RenameTable(
                name: "Customers",
                schema: "Customers",
                newName: "Customers");

            migrationBuilder.RenameTable(
                name: "CustomerPayments",
                schema: "Customers",
                newName: "CustomerPayments");

            migrationBuilder.RenameTable(
                name: "CreditTerms",
                schema: "Customers",
                newName: "CreditTerms");

            migrationBuilder.RenameTable(
                name: "CreditPeriods",
                schema: "Customers",
                newName: "CreditPeriods");

            migrationBuilder.RenameTable(
                name: "Categories",
                schema: "Catalog",
                newName: "Categories");

            migrationBuilder.RenameTable(
                name: "Brands",
                schema: "Catalog",
                newName: "Brands");
        }
    }
}
