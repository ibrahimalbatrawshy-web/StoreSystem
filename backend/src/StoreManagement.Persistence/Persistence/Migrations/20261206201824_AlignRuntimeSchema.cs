using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StoreManagement.Persistence.Persistence.Migrations;

public partial class AlignRuntimeSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Earlier migrations already created the remaining indexes and constraints.
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [Cash].[CashSessions] WHERE [Status] = 1
                       GROUP BY [CashRegisterId] HAVING COUNT(*) > 1)
                THROW 51000, 'Reconcile duplicate open shifts before applying this migration.', 1;
            IF EXISTS (SELECT 1 FROM [Customers].[PaymentAllocations]
                       GROUP BY [CustomerPaymentId], [SalesInvoiceId] HAVING COUNT(*) > 1)
                THROW 51001, 'Reconcile duplicate payment allocations before applying this migration.', 1;
            """);

        migrationBuilder.DropIndex(
            name: "IX_Customers_Phone", schema: "Customers", table: "Customers");
        migrationBuilder.AlterColumn<string>(
            name: "Phone", schema: "Customers", table: "Customers",
            type: "nvarchar(50)", maxLength: 50, nullable: true,
            oldClrType: typeof(string), oldType: "nvarchar(40)", oldMaxLength: 40, oldNullable: true);
        migrationBuilder.CreateIndex(
            name: "IX_Customers_Phone", schema: "Customers", table: "Customers", column: "Phone");
        migrationBuilder.AlterColumn<string>(
            name: "Notes", schema: "Customers", table: "CustomerPayments",
            type: "nvarchar(500)", maxLength: 500, nullable: true,
            oldClrType: typeof(string), oldType: "nvarchar(300)", oldMaxLength: 300, oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_CashSessions_CashRegisterId", schema: "Cash", table: "CashSessions",
            column: "CashRegisterId", unique: true, filter: "[Status] = 1");
        migrationBuilder.CreateIndex(
            name: "IX_CustomerTransactions_CustomerId_TransactionDateUtc", schema: "Customers", table: "CustomerTransactions",
            columns: ["CustomerId", "TransactionDateUtc"]);
        migrationBuilder.CreateIndex(
            name: "IX_PaymentAllocations_CustomerPaymentId_SalesInvoiceId", schema: "Customers", table: "PaymentAllocations",
            columns: ["CustomerPaymentId", "SalesInvoiceId"], unique: true);
        migrationBuilder.DropIndex(
            name: "IX_PaymentAllocations_CustomerPaymentId", schema: "Customers", table: "PaymentAllocations");
        migrationBuilder.CreateIndex(
            name: "IX_PaymentAllocations_SalesInvoiceId", schema: "Customers", table: "PaymentAllocations",
            column: "SalesInvoiceId");
        migrationBuilder.CreateIndex(
            name: "IX_PurchaseInvoices_InvoiceDateUtc_Status", schema: "Purchasing", table: "PurchaseInvoices",
            columns: ["InvoiceDateUtc", "Status"]);
        migrationBuilder.CreateIndex(
            name: "IX_SupplierTransactions_SupplierId_TransactionDateUtc", schema: "Purchasing", table: "SupplierTransactions",
            columns: ["SupplierId", "TransactionDateUtc"]);
        migrationBuilder.CreateIndex(
            name: "IX_SalesReturns_CustomerId", schema: "Sales", table: "SalesReturns", column: "CustomerId");
        migrationBuilder.AddForeignKey(
            name: "FK_SalesReturns_Customers_CustomerId", schema: "Sales", table: "SalesReturns", column: "CustomerId",
            principalSchema: "Customers", principalTable: "Customers", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_SalesReturns_Customers_CustomerId", schema: "Sales", table: "SalesReturns");
        migrationBuilder.DropIndex(name: "IX_SalesReturns_CustomerId", schema: "Sales", table: "SalesReturns");
        migrationBuilder.DropIndex(
            name: "IX_SupplierTransactions_SupplierId_TransactionDateUtc", schema: "Purchasing", table: "SupplierTransactions");
        migrationBuilder.DropIndex(
            name: "IX_PurchaseInvoices_InvoiceDateUtc_Status", schema: "Purchasing", table: "PurchaseInvoices");
        migrationBuilder.DropIndex(
            name: "IX_PaymentAllocations_SalesInvoiceId", schema: "Customers", table: "PaymentAllocations");
        migrationBuilder.CreateIndex(
            name: "IX_PaymentAllocations_CustomerPaymentId", schema: "Customers", table: "PaymentAllocations", column: "CustomerPaymentId");
        migrationBuilder.DropIndex(
            name: "IX_PaymentAllocations_CustomerPaymentId_SalesInvoiceId", schema: "Customers", table: "PaymentAllocations");
        migrationBuilder.DropIndex(
            name: "IX_CustomerTransactions_CustomerId_TransactionDateUtc", schema: "Customers", table: "CustomerTransactions");
        migrationBuilder.DropIndex(name: "IX_CashSessions_CashRegisterId", schema: "Cash", table: "CashSessions");

        migrationBuilder.AlterColumn<string>(
            name: "Notes", schema: "Customers", table: "CustomerPayments",
            type: "nvarchar(300)", maxLength: 300, nullable: true,
            oldClrType: typeof(string), oldType: "nvarchar(500)", oldMaxLength: 500, oldNullable: true);
        migrationBuilder.DropIndex(
            name: "IX_Customers_Phone", schema: "Customers", table: "Customers");
        migrationBuilder.AlterColumn<string>(
            name: "Phone", schema: "Customers", table: "Customers",
            type: "nvarchar(40)", maxLength: 40, nullable: true,
            oldClrType: typeof(string), oldType: "nvarchar(50)", oldMaxLength: 50, oldNullable: true);
        migrationBuilder.CreateIndex(
            name: "IX_Customers_Phone", schema: "Customers", table: "Customers", column: "Phone");
    }
}
