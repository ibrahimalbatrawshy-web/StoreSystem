using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StoreManagement.Domain.Catalog;

namespace StoreManagement.Infrastructure.Persistence.Configurations;

internal static class ConfigurationExtensions
{
    public static void ConfigureAudit<TEntity>(this EntityTypeBuilder<TEntity> builder) where TEntity : Entity
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Categories", "Catalog"); builder.ConfigureAudit();
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired(); builder.Property(x => x.NameAr).HasMaxLength(120);
        builder.HasIndex(x => x.Code).IsUnique(); builder.HasIndex(x => new { x.Name, x.ParentCategoryId }).IsUnique();
        builder.HasOne<Category>().WithMany().HasForeignKey(x => x.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public void Configure(EntityTypeBuilder<Brand> builder)
    {
        builder.ToTable("Brands", "Catalog"); builder.ConfigureAudit();
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired(); builder.Property(x => x.Name).HasMaxLength(120).IsRequired(); builder.Property(x => x.NameAr).HasMaxLength(120);
        builder.HasIndex(x => x.Code).IsUnique(); builder.HasIndex(x => x.Name).IsUnique();
    }
}

public sealed class UnitConfiguration : IEntityTypeConfiguration<Unit>
{
    public void Configure(EntityTypeBuilder<Unit> builder)
    {
        builder.ToTable("Units", "Catalog"); builder.ConfigureAudit();
        builder.Property(x => x.Code).HasMaxLength(20).IsRequired(); builder.Property(x => x.Name).HasMaxLength(60).IsRequired(); builder.Property(x => x.NameAr).HasMaxLength(60); builder.Property(x => x.Symbol).HasMaxLength(10);
        builder.Property(x => x.UnitKind).HasConversion<short>(); builder.HasIndex(x => x.Code).IsUnique(); builder.HasIndex(x => x.Name).IsUnique();
    }
}

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products", "Catalog"); builder.ConfigureAudit();
        builder.Property(x => x.SKU).HasMaxLength(50).IsRequired(); builder.Property(x => x.Name).HasMaxLength(200).IsRequired(); builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.ProductType).HasConversion<short>(); builder.Property(x => x.ReorderLevelBaseQuantity).HasPrecision(18, 3);
        builder.HasIndex(x => x.SKU).IsUnique(); builder.HasIndex(x => new { x.CategoryId, x.IsActive }); builder.HasIndex(x => x.Name);
        builder.HasOne(x => x.Category).WithMany(x => x.Products).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Brand).WithMany(x => x.Products).HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.BaseUnit).WithMany().HasForeignKey(x => x.BaseUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductUnitConfiguration : IEntityTypeConfiguration<ProductUnit>
{
    public void Configure(EntityTypeBuilder<ProductUnit> builder)
    {
        builder.ToTable("ProductUnits", "Catalog"); builder.ConfigureAudit();
        builder.Property(x => x.ConversionToBase).HasPrecision(18, 6); builder.Property(x => x.DefaultPurchasePrice).HasPrecision(18, 4); builder.Property(x => x.DefaultRetailPrice).HasPrecision(18, 4); builder.Property(x => x.MinimumSaleQuantity).HasPrecision(18, 3);
        builder.HasIndex(x => new { x.ProductId, x.UnitId }).IsUnique();
        builder.HasOne(x => x.Product).WithMany(x => x.ProductUnits).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Unit).WithMany(x => x.ProductUnits).HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductBarcodeConfiguration : IEntityTypeConfiguration<ProductBarcode>
{
    public void Configure(EntityTypeBuilder<ProductBarcode> builder)
    {
        builder.ToTable("ProductBarcodes", "Catalog"); builder.ConfigureAudit();
        builder.Property(x => x.Barcode).HasMaxLength(50).IsRequired(); builder.Property(x => x.BarcodeType).HasConversion<short>();
        builder.HasIndex(x => x.Barcode).IsUnique();
        builder.HasOne(x => x.ProductUnit).WithMany(x => x.Barcodes).HasForeignKey(x => x.ProductUnitId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PriceTypeConfiguration : IEntityTypeConfiguration<PriceType>
{
    public void Configure(EntityTypeBuilder<PriceType> builder)
    {
        builder.ToTable("PriceTypes", "Catalog"); builder.ConfigureAudit();
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired(); builder.Property(x => x.Name).HasMaxLength(80).IsRequired(); builder.Property(x => x.NameAr).HasMaxLength(80); builder.Property(x => x.PriceRole).HasConversion<short>();
        builder.HasIndex(x => x.Code).IsUnique(); builder.HasIndex(x => x.IsDefault).IsUnique().HasFilter("[IsDefault] = 1");
    }
}

public sealed class ProductUnitPriceConfiguration : IEntityTypeConfiguration<ProductUnitPrice>
{
    public void Configure(EntityTypeBuilder<ProductUnitPrice> builder)
    {
        builder.ToTable("ProductUnitPrices", "Catalog"); builder.ConfigureAudit();
        builder.Property(x => x.UnitPrice).HasPrecision(18, 4); builder.Property(x => x.CostPrice).HasPrecision(18, 4); builder.Property(x => x.MinimumQuantity).HasPrecision(18, 3);
        builder.HasIndex(x => new { x.ProductUnitId, x.PriceTypeId, x.EffectiveFromUtc });
        builder.HasOne(x => x.ProductUnit).WithMany(x => x.Prices).HasForeignKey(x => x.ProductUnitId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.PriceType).WithMany(x => x.ProductUnitPrices).HasForeignKey(x => x.PriceTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DiscountRuleConfiguration : IEntityTypeConfiguration<DiscountRule>
{
    public void Configure(EntityTypeBuilder<DiscountRule> builder)
    {
        builder.ToTable("DiscountRules", "Catalog"); builder.ConfigureAudit();
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired(); builder.Property(x => x.Name).HasMaxLength(150).IsRequired(); builder.Property(x => x.DiscountType).HasConversion<short>(); builder.Property(x => x.Value).HasPrecision(18, 4); builder.Property(x => x.MinimumQuantity).HasPrecision(18, 3); builder.Property(x => x.MinimumAmount).HasPrecision(18, 2);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasOne<PriceType>().WithMany().HasForeignKey(x => x.PriceTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}
