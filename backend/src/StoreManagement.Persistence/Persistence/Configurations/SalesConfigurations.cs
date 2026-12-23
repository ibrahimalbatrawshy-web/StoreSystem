using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StoreManagement.Domain.Catalog;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Sales;

namespace StoreManagement.Infrastructure.Persistence.Configurations;

public sealed class PaymentMethodConfiguration : IEntityTypeConfiguration<PaymentMethod>
{
    public void Configure(EntityTypeBuilder<PaymentMethod> builder)
    {
        builder.ToTable("PaymentMethods", "Sales"); builder.ConfigureAudit();
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired(); builder.Property(x => x.Name).HasMaxLength(80).IsRequired(); builder.Property(x => x.NameAr).HasMaxLength(80); builder.Property(x => x.MethodType).HasConversion<short>();
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

public sealed class SalesInvoiceConfiguration : IEntityTypeConfiguration<SalesInvoice>
{
    public void Configure(EntityTypeBuilder<SalesInvoice> builder)
    {
        builder.ToTable("SalesInvoices", "Sales"); builder.ConfigureAudit();
        builder.Property(x => x.InvoiceNumber).HasMaxLength(50).IsRequired(); builder.Property(x => x.Status).HasConversion<short>(); builder.Property(x => x.Subtotal).HasPrecision(18, 2); builder.Property(x => x.DiscountTotal).HasPrecision(18, 2); builder.Property(x => x.TaxableTotal).HasPrecision(18, 2); builder.Property(x => x.TaxTotal).HasPrecision(18, 2); builder.Property(x => x.GrandTotal).HasPrecision(18, 2); builder.Property(x => x.PaidTotal).HasPrecision(18, 2); builder.Property(x => x.ChangeAmount).HasPrecision(18, 2); builder.Ignore(x => x.BalanceDue);
        builder.HasIndex(x => x.InvoiceNumber).IsUnique(); builder.HasIndex(x => new { x.InvoiceDateUtc, x.Status }); builder.HasIndex(x => x.CustomerId); builder.HasIndex(x => x.CashSessionId);
        builder.HasOne(x => x.PriceType).WithMany().HasForeignKey(x => x.PriceTypeId).OnDelete(DeleteBehavior.Restrict); builder.HasOne<StoreManagement.Domain.Inventory.Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict); builder.HasOne<StoreManagement.Domain.Cash.CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict); builder.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.SalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SalesInvoiceLineConfiguration : IEntityTypeConfiguration<SalesInvoiceLine>
{
    public void Configure(EntityTypeBuilder<SalesInvoiceLine> builder)
    {
        builder.ToTable("SalesInvoiceLines", "Sales"); builder.HasKey(x => x.Id); builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.ProductNameSnapshot).HasMaxLength(200).IsRequired(); builder.Property(x => x.UnitNameSnapshot).HasMaxLength(60).IsRequired(); builder.Property(x => x.Quantity).HasPrecision(18, 3); builder.Property(x => x.ConversionToBaseSnapshot).HasPrecision(18, 6); builder.Property(x => x.QuantityBase).HasPrecision(18, 3); builder.Property(x => x.UnitPrice).HasPrecision(18, 4); builder.Property(x => x.GrossAmount).HasPrecision(18, 2); builder.Property(x => x.DiscountAmount).HasPrecision(18, 2); builder.Property(x => x.TaxableAmount).HasPrecision(18, 2); builder.Property(x => x.TaxRateSnapshot).HasPrecision(9, 4); builder.Property(x => x.TaxAmount).HasPrecision(18, 2); builder.Property(x => x.LineTotal).HasPrecision(18, 2); builder.Property(x => x.CostAtSale).HasPrecision(18, 4);
        builder.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict); builder.HasOne(x => x.ProductUnit).WithMany().HasForeignKey(x => x.ProductUnitId).OnDelete(DeleteBehavior.Restrict); builder.HasOne<StoreManagement.Domain.Catalog.DiscountRule>().WithMany().HasForeignKey(x => x.DiscountRuleId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SalesPaymentConfiguration : IEntityTypeConfiguration<SalesPayment>
{
    public void Configure(EntityTypeBuilder<SalesPayment> builder)
    {
        builder.ToTable("SalesPayments", "Sales"); builder.HasKey(x => x.Id); builder.Property(x => x.Id).ValueGeneratedOnAdd(); builder.Property(x => x.Amount).HasPrecision(18, 2); builder.Property(x => x.ReferenceNumber).HasMaxLength(100); builder.Property(x => x.Status).HasConversion<short>(); builder.HasIndex(x => new { x.SalesInvoiceId, x.PaymentDateUtc }); builder.HasIndex(x => x.CashSessionId); builder.HasOne(x => x.SalesInvoice).WithMany().HasForeignKey(x => x.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict); builder.HasOne(x => x.PaymentMethod).WithMany().HasForeignKey(x => x.PaymentMethodId).OnDelete(DeleteBehavior.Restrict); builder.HasOne<StoreManagement.Domain.Cash.CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SalesReturnConfiguration : IEntityTypeConfiguration<SalesReturn>
{
    public void Configure(EntityTypeBuilder<SalesReturn> builder)
    {
        builder.ToTable("SalesReturns", "Sales");
        builder.ConfigureAudit();
        builder.Property(x => x.ReturnNumber).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Status).HasConversion<short>();
        builder.Property(x => x.Subtotal).HasPrecision(18, 2);
        builder.Property(x => x.TaxTotal).HasPrecision(18, 2);
        builder.Property(x => x.GrandTotal).HasPrecision(18, 2);
        builder.HasIndex(x => x.ReturnNumber).IsUnique();
        builder.HasIndex(x => x.CustomerId);
        builder.HasIndex(x => x.OriginalSalesInvoiceId);
        builder.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SalesInvoice>().WithMany().HasForeignKey(x => x.OriginalSalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.SalesReturnId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SalesReturnLineConfiguration : IEntityTypeConfiguration<SalesReturnLine>
{
    public void Configure(EntityTypeBuilder<SalesReturnLine> builder)
    {
        builder.ToTable("SalesReturnLines", "Sales");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Quantity).HasPrecision(18, 3);
        builder.Property(x => x.QuantityBase).HasPrecision(18, 3);
        builder.Property(x => x.UnitPriceSnapshot).HasPrecision(18, 4);
        builder.Property(x => x.TaxRateSnapshot).HasPrecision(9, 4);
        builder.Property(x => x.GrossAmount).HasPrecision(18, 2);
        builder.Property(x => x.TaxAmount).HasPrecision(18, 2);
        builder.Property(x => x.LineTotal).HasPrecision(18, 2);
        builder.Property(x => x.CostAtReturn).HasPrecision(18, 4);
        builder.Property(x => x.ReturnCondition).HasConversion<short>();
        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductUnit>().WithMany().HasForeignKey(x => x.ProductUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class HeldSaleConfiguration : IEntityTypeConfiguration<HeldSale>
{
    public void Configure(EntityTypeBuilder<HeldSale> builder)
    {
        builder.ToTable("HeldSales", "Sales"); builder.ConfigureAudit();
        builder.Property(x => x.HoldNumber).HasMaxLength(50).IsRequired();
        builder.HasIndex(x => x.HoldNumber).IsUnique();
        builder.HasOne<StoreManagement.Domain.Customers.Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StoreManagement.Domain.Cash.CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StoreManagement.Domain.Inventory.Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
    }
}
