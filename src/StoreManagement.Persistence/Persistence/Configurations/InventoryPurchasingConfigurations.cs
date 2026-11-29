using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StoreManagement.Domain.Catalog;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Domain.Sales;

namespace StoreManagement.Infrastructure.Persistence.Configurations;

public sealed class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> builder)
    {
        builder.ToTable("Warehouses", "Inventory"); builder.ConfigureAudit();
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired(); builder.Property(x => x.Name).HasMaxLength(120).IsRequired(); builder.Property(x => x.NameAr).HasMaxLength(120); builder.Property(x => x.Address).HasMaxLength(300);
        builder.HasIndex(x => x.Code).IsUnique(); builder.HasIndex(x => x.IsDefault).IsUnique().HasFilter("[IsDefault] = 1");
    }
}

public sealed class StockBalanceConfiguration : IEntityTypeConfiguration<StockBalance>
{
    public void Configure(EntityTypeBuilder<StockBalance> builder)
    {
        builder.ToTable("StockBalances", "Inventory"); builder.HasKey(x => new { x.WarehouseId, x.ProductId });
        builder.Property(x => x.QuantityBase).HasPrecision(18, 3); builder.Property(x => x.ReservedBase).HasPrecision(18, 3); builder.Property(x => x.AverageCostBase).HasPrecision(18, 4); builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.ProductId); builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict); builder.HasOne<StoreManagement.Domain.Catalog.Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("StockMovements", "Inventory"); builder.HasKey(x => x.Id); builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.MovementType).HasConversion<short>(); builder.Property(x => x.QuantityBase).HasPrecision(18, 3); builder.Property(x => x.QuantityBeforeBase).HasPrecision(18, 3); builder.Property(x => x.QuantityAfterBase).HasPrecision(18, 3); builder.Property(x => x.UnitCostBase).HasPrecision(18, 4); builder.Property(x => x.TotalCost).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.WarehouseId, x.ProductId, x.MovementAtUtc }); builder.HasIndex(x => new { x.SourceDocumentType, x.SourceDocumentId });
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict); builder.HasOne<StoreManagement.Domain.Catalog.Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict); builder.HasOne<StockMovement>().WithMany().HasForeignKey(x => x.ReversalOfMovementId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockAdjustmentConfiguration : IEntityTypeConfiguration<StockAdjustmentDocument>
{
    public void Configure(EntityTypeBuilder<StockAdjustmentDocument> builder)
    {
        builder.ToTable("StockAdjustmentDocuments", "Inventory"); builder.ConfigureAudit(); builder.Property(x => x.DocumentNumber).HasMaxLength(40).IsRequired(); builder.Property(x => x.ReasonCode).HasConversion<short>(); builder.Property(x => x.Status).HasConversion<short>(); builder.Property(x => x.Notes).HasMaxLength(500); builder.HasIndex(x => x.DocumentNumber).IsUnique();
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict); builder.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.StockAdjustmentDocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class StockAdjustmentLineConfiguration : IEntityTypeConfiguration<StockAdjustmentLine>
{
    public void Configure(EntityTypeBuilder<StockAdjustmentLine> builder)
    {
        builder.ToTable("StockAdjustmentLines", "Inventory"); builder.HasKey(x => x.Id); builder.Property(x => x.Id).ValueGeneratedOnAdd(); builder.Property(x => x.QuantityDeltaBase).HasPrecision(18, 3); builder.Property(x => x.UnitCostBase).HasPrecision(18, 4); builder.Property(x => x.Reason).HasMaxLength(300); builder.HasIndex(x => new { x.StockAdjustmentDocumentId, x.ProductId }).IsUnique(); builder.HasOne<StoreManagement.Domain.Catalog.Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockCountConfiguration : IEntityTypeConfiguration<StockCountDocument>
{
    public void Configure(EntityTypeBuilder<StockCountDocument> builder)
    {
        builder.ToTable("StockCountDocuments", "Inventory"); builder.ConfigureAudit(); builder.Property(x => x.DocumentNumber).HasMaxLength(40).IsRequired(); builder.Property(x => x.Status).HasConversion<short>(); builder.HasIndex(x => x.DocumentNumber).IsUnique(); builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict); builder.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.StockCountDocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class StockCountLineConfiguration : IEntityTypeConfiguration<StockCountLine>
{
    public void Configure(EntityTypeBuilder<StockCountLine> builder)
    {
        builder.ToTable("StockCountLines", "Inventory"); builder.HasKey(x => x.Id); builder.Property(x => x.Id).ValueGeneratedOnAdd(); builder.Property(x => x.SystemQuantityBase).HasPrecision(18, 3); builder.Property(x => x.CountedQuantityBase).HasPrecision(18, 3); builder.Property(x => x.UnitCostBase).HasPrecision(18, 4); builder.Ignore(x => x.VarianceQuantityBase); builder.HasIndex(x => new { x.StockCountDocumentId, x.ProductId }).IsUnique(); builder.HasOne<StoreManagement.Domain.Catalog.Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupplierTypeConfiguration : IEntityTypeConfiguration<SupplierType>
{
    public void Configure(EntityTypeBuilder<SupplierType> builder)
    {
        builder.ToTable("SupplierTypes", "Purchasing");
        builder.ConfigureAudit();
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(100);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => x.Name).IsUnique();
    }
}

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("Suppliers", "Purchasing"); builder.ConfigureAudit();
        builder.Property(x => x.SupplierCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.Phone).HasMaxLength(50);
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.TaxNumber).HasMaxLength(50);
        builder.Property(x => x.Address).HasMaxLength(300);
        builder.Property(x => x.CreditLimit).HasPrecision(18, 2);
        builder.HasIndex(x => x.SupplierCode).IsUnique();
        builder.HasOne(x => x.SupplierType).WithMany().HasForeignKey(x => x.SupplierTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CreditTerms>().WithMany().HasForeignKey(x => x.CreditTermsId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PurchaseInvoiceConfiguration : IEntityTypeConfiguration<PurchaseInvoice>
{
    public void Configure(EntityTypeBuilder<PurchaseInvoice> builder)
    {
        builder.ToTable("PurchaseInvoices", "Purchasing");
        builder.ConfigureAudit();
        builder.Property(x => x.InvoiceNumber).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Status).HasConversion<short>();
        builder.Property(x => x.Subtotal).HasPrecision(18, 2);
        builder.Property(x => x.DiscountTotal).HasPrecision(18, 2);
        builder.Property(x => x.TaxTotal).HasPrecision(18, 2);
        builder.Property(x => x.GrandTotal).HasPrecision(18, 2);
        builder.Property(x => x.PaidTotal).HasPrecision(18, 2);
        builder.Ignore(x => x.BalanceDue);
        builder.HasIndex(x => x.InvoiceNumber).IsUnique();
        builder.HasIndex(x => new { x.InvoiceDateUtc, x.Status });
        builder.HasIndex(x => x.WarehouseId);
        builder.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.PurchaseInvoiceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PurchaseInvoiceLineConfiguration : IEntityTypeConfiguration<PurchaseInvoiceLine>
{
    public void Configure(EntityTypeBuilder<PurchaseInvoiceLine> builder)
    {
        builder.ToTable("PurchaseInvoiceLines", "Purchasing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Quantity).HasPrecision(18, 3);
        builder.Property(x => x.ConversionToBaseSnapshot).HasPrecision(18, 6);
        builder.Property(x => x.QuantityBase).HasPrecision(18, 3);
        builder.Property(x => x.UnitCost).HasPrecision(18, 4);
        builder.Property(x => x.GrossAmount).HasPrecision(18, 2);
        builder.Property(x => x.DiscountAmount).HasPrecision(18, 2);
        builder.Property(x => x.TaxRateSnapshot).HasPrecision(9, 4);
        builder.Property(x => x.TaxAmount).HasPrecision(18, 2);
        builder.Property(x => x.LineTotal).HasPrecision(18, 2);
        builder.Property(x => x.BatchNumber).HasMaxLength(50);
        builder.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ProductUnit).WithMany().HasForeignKey(x => x.ProductUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PurchaseReturnConfiguration : IEntityTypeConfiguration<PurchaseReturn>
{
    public void Configure(EntityTypeBuilder<PurchaseReturn> builder)
    {
        builder.ToTable("PurchaseReturns", "Purchasing");
        builder.ConfigureAudit();
        builder.Property(x => x.ReturnNumber).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Status).HasConversion<short>();
        builder.Property(x => x.Subtotal).HasPrecision(18, 2);
        builder.Property(x => x.TaxTotal).HasPrecision(18, 2);
        builder.Property(x => x.GrandTotal).HasPrecision(18, 2);
        builder.HasIndex(x => x.ReturnNumber).IsUnique();
        builder.HasIndex(x => x.WarehouseId);
        builder.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.OriginalPurchaseInvoice).WithMany().HasForeignKey(x => x.OriginalPurchaseInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.PurchaseReturnId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PurchaseReturnLineConfiguration : IEntityTypeConfiguration<PurchaseReturnLine>
{
    public void Configure(EntityTypeBuilder<PurchaseReturnLine> builder)
    {
        builder.ToTable("PurchaseReturnLines", "Purchasing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Quantity).HasPrecision(18, 3);
        builder.Property(x => x.QuantityBase).HasPrecision(18, 3);
        builder.Property(x => x.UnitCostSnapshot).HasPrecision(18, 4);
        builder.Property(x => x.TaxRateSnapshot).HasPrecision(9, 4);
        builder.Property(x => x.GrossAmount).HasPrecision(18, 2);
        builder.Property(x => x.TaxAmount).HasPrecision(18, 2);
        builder.Property(x => x.LineTotal).HasPrecision(18, 2);
        builder.Property(x => x.ReturnCondition).HasConversion<short>();
        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductUnit>().WithMany().HasForeignKey(x => x.ProductUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupplierTransactionConfiguration : IEntityTypeConfiguration<SupplierTransaction>
{
    public void Configure(EntityTypeBuilder<SupplierTransaction> builder)
    {
        builder.ToTable("SupplierTransactions", "Purchasing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.TransactionType).HasConversion<short>();
        builder.Property(x => x.Debit).HasPrecision(18, 2);
        builder.Property(x => x.Credit).HasPrecision(18, 2);
        builder.Property(x => x.RunningBalance).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.SupplierId, x.TransactionDateUtc });
        builder.HasIndex(x => new { x.DocumentType, x.DocumentId });
        builder.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SupplierTransaction>().WithMany().HasForeignKey(x => x.ReversalOfTransactionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupplierPaymentConfiguration : IEntityTypeConfiguration<SupplierPayment>
{
    public void Configure(EntityTypeBuilder<SupplierPayment> builder)
    {
        builder.ToTable("SupplierPayments", "Purchasing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.PaymentNumber).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.Status).HasConversion<short>();
        builder.HasIndex(x => x.PaymentNumber).IsUnique();
        builder.HasIndex(x => new { x.SupplierId, x.PaymentDateUtc });
        builder.HasIndex(x => x.CashSessionId);
        builder.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.PaymentMethod).WithMany().HasForeignKey(x => x.PaymentMethodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StoreManagement.Domain.Cash.CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupplierPaymentAllocationConfiguration : IEntityTypeConfiguration<SupplierPaymentAllocation>
{
    public void Configure(EntityTypeBuilder<SupplierPaymentAllocation> builder)
    {
        builder.ToTable("SupplierPaymentAllocations", "Purchasing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.AllocatedAmount).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.SupplierPaymentId, x.PurchaseInvoiceId }).IsUnique();
        builder.HasOne(x => x.SupplierPayment).WithMany(x => x.Allocations).HasForeignKey(x => x.SupplierPaymentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PurchaseInvoice>().WithMany().HasForeignKey(x => x.PurchaseInvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}
