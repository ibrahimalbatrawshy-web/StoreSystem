using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace StoreManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompleteDatabaseSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "TaxNumber",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "SupplierCode",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Phone",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NameAr",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AddColumn<long>(
                name: "CreditTermsId",
                schema: "Purchasing",
                table: "Suppliers",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "SupplierTypeId",
                schema: "Purchasing",
                table: "Suppliers",
                type: "bigint",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "HoldNumber",
                schema: "Sales",
                table: "HeldSales",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<long>(
                name: "WarehouseId",
                schema: "Sales",
                table: "HeldSales",
                type: "bigint",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NameAr",
                schema: "Customers",
                table: "CreditTerms",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "Customers",
                table: "CreditTerms",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                schema: "Customers",
                table: "CreditTerms",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateTable(
                name: "SupplierTypes",
                schema: "Purchasing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    ModifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SupplierPayments",
                schema: "Purchasing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PaymentNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SupplierId = table.Column<long>(type: "bigint", nullable: false),
                    PaymentMethodId = table.Column<long>(type: "bigint", nullable: false),
                    PaymentDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CashSessionId = table.Column<long>(type: "bigint", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierPayments_CashSessions_CashSessionId",
                        column: x => x.CashSessionId,
                        principalSchema: "Cash",
                        principalTable: "CashSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierPayments_PaymentMethods_PaymentMethodId",
                        column: x => x.PaymentMethodId,
                        principalSchema: "Sales",
                        principalTable: "PaymentMethods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierPayments_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "Purchasing",
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierPaymentAllocations",
                schema: "Purchasing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierPaymentId = table.Column<long>(type: "bigint", nullable: false),
                    PurchaseInvoiceId = table.Column<long>(type: "bigint", nullable: false),
                    AllocatedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AllocationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierPaymentAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierPaymentAllocations_PurchaseInvoices_PurchaseInvoiceId",
                        column: x => x.PurchaseInvoiceId,
                        principalSchema: "Purchasing",
                        principalTable: "PurchaseInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierPaymentAllocations_SupplierPayments_SupplierPaymentId",
                        column: x => x.SupplierPaymentId,
                        principalSchema: "Purchasing",
                        principalTable: "SupplierPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "Purchasing",
                table: "SupplierTypes",
                columns: new[] { "Id", "Code", "CreatedAtUtc", "CreatedByUserId", "IsActive", "ModifiedAtUtc", "ModifiedByUserId", "Name", "NameAr" },
                values: new object[,]
                {
                    { 1L, "WHOLESALER", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, null, null, "Wholesaler", "تاجر جملة" },
                    { 2L, "DISTRIBUTOR", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, null, null, "Distributor", "موزع" },
                    { 3L, "MANUFACTURER", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, null, null, "Manufacturer", "مصنع" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_CreditTermsId",
                schema: "Purchasing",
                table: "Suppliers",
                column: "CreditTermsId");

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_SupplierTypeId",
                schema: "Purchasing",
                table: "Suppliers",
                column: "SupplierTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSales_CashSessionId",
                schema: "Sales",
                table: "HeldSales",
                column: "CashSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSales_CustomerId",
                schema: "Sales",
                table: "HeldSales",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSales_WarehouseId",
                schema: "Sales",
                table: "HeldSales",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_CashSessionId",
                schema: "Customers",
                table: "CustomerPayments",
                column: "CashSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_CashSessions_ClosedByUserId",
                schema: "Cash",
                table: "CashSessions",
                column: "ClosedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CashSessions_OpenedByUserId",
                schema: "Cash",
                table: "CashSessions",
                column: "OpenedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_CancelledByUserId",
                schema: "Cash",
                table: "Expenses",
                column: "CancelledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_PostedByUserId",
                schema: "Cash",
                table: "Expenses",
                column: "PostedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPaymentAllocations_PurchaseInvoiceId",
                schema: "Purchasing",
                table: "SupplierPaymentAllocations",
                column: "PurchaseInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPaymentAllocations_SupplierPaymentId_PurchaseInvoiceId",
                schema: "Purchasing",
                table: "SupplierPaymentAllocations",
                columns: new[] { "SupplierPaymentId", "PurchaseInvoiceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_CashSessionId",
                schema: "Purchasing",
                table: "SupplierPayments",
                column: "CashSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_PaymentMethodId",
                schema: "Purchasing",
                table: "SupplierPayments",
                column: "PaymentMethodId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_PaymentNumber",
                schema: "Purchasing",
                table: "SupplierPayments",
                column: "PaymentNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_SupplierId_PaymentDateUtc",
                schema: "Purchasing",
                table: "SupplierPayments",
                columns: new[] { "SupplierId", "PaymentDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierTypes_Code",
                schema: "Purchasing",
                table: "SupplierTypes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierTypes_Name",
                schema: "Purchasing",
                table: "SupplierTypes",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_CashSessions_Users_ClosedByUserId",
                schema: "Cash",
                table: "CashSessions",
                column: "ClosedByUserId",
                principalSchema: "Security",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashSessions_Users_OpenedByUserId",
                schema: "Cash",
                table: "CashSessions",
                column: "OpenedByUserId",
                principalSchema: "Security",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_Users_CancelledByUserId",
                schema: "Cash",
                table: "Expenses",
                column: "CancelledByUserId",
                principalSchema: "Security",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_Users_PostedByUserId",
                schema: "Cash",
                table: "Expenses",
                column: "PostedByUserId",
                principalSchema: "Security",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerPayments_CashSessions_CashSessionId",
                schema: "Customers",
                table: "CustomerPayments",
                column: "CashSessionId",
                principalSchema: "Cash",
                principalTable: "CashSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSales_CashSessions_CashSessionId",
                schema: "Sales",
                table: "HeldSales",
                column: "CashSessionId",
                principalSchema: "Cash",
                principalTable: "CashSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSales_Customers_CustomerId",
                schema: "Sales",
                table: "HeldSales",
                column: "CustomerId",
                principalSchema: "Customers",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSales_Warehouses_WarehouseId",
                schema: "Sales",
                table: "HeldSales",
                column: "WarehouseId",
                principalSchema: "Inventory",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_CashSessions_CashSessionId",
                schema: "Sales",
                table: "SalesInvoices",
                column: "CashSessionId",
                principalSchema: "Cash",
                principalTable: "CashSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesPayments_CashSessions_CashSessionId",
                schema: "Sales",
                table: "SalesPayments",
                column: "CashSessionId",
                principalSchema: "Cash",
                principalTable: "CashSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Suppliers_CreditTerms_CreditTermsId",
                schema: "Purchasing",
                table: "Suppliers",
                column: "CreditTermsId",
                principalSchema: "Customers",
                principalTable: "CreditTerms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Suppliers_SupplierTypes_SupplierTypeId",
                schema: "Purchasing",
                table: "Suppliers",
                column: "SupplierTypeId",
                principalSchema: "Purchasing",
                principalTable: "SupplierTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CashSessions_Users_ClosedByUserId",
                schema: "Cash",
                table: "CashSessions");

            migrationBuilder.DropForeignKey(
                name: "FK_CashSessions_Users_OpenedByUserId",
                schema: "Cash",
                table: "CashSessions");

            migrationBuilder.DropForeignKey(
                name: "FK_Expenses_Users_CancelledByUserId",
                schema: "Cash",
                table: "Expenses");

            migrationBuilder.DropForeignKey(
                name: "FK_Expenses_Users_PostedByUserId",
                schema: "Cash",
                table: "Expenses");

            migrationBuilder.DropForeignKey(
                name: "FK_CustomerPayments_CashSessions_CashSessionId",
                schema: "Customers",
                table: "CustomerPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_HeldSales_CashSessions_CashSessionId",
                schema: "Sales",
                table: "HeldSales");

            migrationBuilder.DropForeignKey(
                name: "FK_HeldSales_Customers_CustomerId",
                schema: "Sales",
                table: "HeldSales");

            migrationBuilder.DropForeignKey(
                name: "FK_HeldSales_Warehouses_WarehouseId",
                schema: "Sales",
                table: "HeldSales");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_CashSessions_CashSessionId",
                schema: "Sales",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesPayments_CashSessions_CashSessionId",
                schema: "Sales",
                table: "SalesPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_Suppliers_CreditTerms_CreditTermsId",
                schema: "Purchasing",
                table: "Suppliers");

            migrationBuilder.DropForeignKey(
                name: "FK_Suppliers_SupplierTypes_SupplierTypeId",
                schema: "Purchasing",
                table: "Suppliers");

            migrationBuilder.DropTable(
                name: "SupplierPaymentAllocations",
                schema: "Purchasing");

            migrationBuilder.DropTable(
                name: "SupplierTypes",
                schema: "Purchasing");

            migrationBuilder.DropTable(
                name: "SupplierPayments",
                schema: "Purchasing");

            migrationBuilder.DropIndex(
                name: "IX_Suppliers_CreditTermsId",
                schema: "Purchasing",
                table: "Suppliers");

            migrationBuilder.DropIndex(
                name: "IX_Suppliers_SupplierTypeId",
                schema: "Purchasing",
                table: "Suppliers");

            migrationBuilder.DropIndex(
                name: "IX_HeldSales_CashSessionId",
                schema: "Sales",
                table: "HeldSales");

            migrationBuilder.DropIndex(
                name: "IX_HeldSales_CustomerId",
                schema: "Sales",
                table: "HeldSales");

            migrationBuilder.DropIndex(
                name: "IX_HeldSales_WarehouseId",
                schema: "Sales",
                table: "HeldSales");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_CashSessionId",
                schema: "Customers",
                table: "CustomerPayments");

            migrationBuilder.DropIndex(
                name: "IX_CashSessions_ClosedByUserId",
                schema: "Cash",
                table: "CashSessions");

            migrationBuilder.DropIndex(
                name: "IX_CashSessions_OpenedByUserId",
                schema: "Cash",
                table: "CashSessions");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_CancelledByUserId",
                schema: "Cash",
                table: "Expenses");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_PostedByUserId",
                schema: "Cash",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "CreditTermsId",
                schema: "Purchasing",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "SupplierTypeId",
                schema: "Purchasing",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                schema: "Sales",
                table: "HeldSales");

            migrationBuilder.AlterColumn<string>(
                name: "TaxNumber",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "SupplierCode",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(40)",
                oldMaxLength: 40);

            migrationBuilder.AlterColumn<string>(
                name: "Phone",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NameAr",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(150)",
                oldMaxLength: 150,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                schema: "Purchasing",
                table: "Suppliers",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(300)",
                oldMaxLength: 300,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "HoldNumber",
                schema: "Sales",
                table: "HeldSales",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "NameAr",
                schema: "Customers",
                table: "CreditTerms",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "Customers",
                table: "CreditTerms",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                schema: "Customers",
                table: "CreditTerms",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30);
        }
    }
}
