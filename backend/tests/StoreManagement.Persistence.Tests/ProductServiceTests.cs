using Microsoft.Extensions.Logging.Abstractions;
using StoreManagement.Domain.Catalog;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Services;
using Xunit;

namespace StoreManagement.Persistence.Tests;

public sealed class ProductServiceTests
{
    [Fact]
    public async Task CreateAndSearchProduct_ShouldSucceed()
    {
        using var fixture = new StoreDbContextFixture();
        await using (var db = fixture.CreateContext())
        {
            db.Categories.Add(new Category("BEV", "Beverages"));
            db.Units.Add(new Unit("PCS", "Piece", UnitKind.Count));
            await db.SaveChangesAsync();
        }

        var factory = new TestDbContextFactory(fixture);
        var service = new ProductService(factory, NullLogger<ProductService>.Instance, TestManager.Instance);

        var cats = await service.GetCategoriesCachedAsync(isArabic: false);
        var units = await service.GetUnitsCachedAsync(isArabic: false);
        Assert.True(cats.IsSuccess);
        Assert.Single(cats.Value);
        Assert.Single(units.Value);

        var create = await service.CreateProductAsync(new CreateProductRequest(
            "EG-9001", "Test Tea", cats.Value[0].Id, units.Value[0].Id, "6221234567890", 10m, 15m));
        Assert.True(create.IsSuccess);

        var dup = await service.CreateProductAsync(new CreateProductRequest(
            "EG-9001", "Duplicate", cats.Value[0].Id, units.Value[0].Id));
        Assert.True(dup.IsFailure);
        Assert.Equal("DUPLICATE_SKU", dup.ErrorCode);

        var byBarcode = await service.FindByBarcodeOrSkuAsync("6221234567890", isArabic: false);
        Assert.True(byBarcode.IsSuccess);
        Assert.NotNull(byBarcode.Value);
        Assert.Equal("EG-9001", byBarcode.Value!.SKU);
        Assert.Equal(15m, byBarcode.Value.DefaultRetailPrice);

        var update = await service.UpdateProductAsync(new UpdateProductRequest(create.Value, 12m, 18m, null));
        Assert.True(update.IsSuccess);

        var updated = await service.GetProductByIdAsync(create.Value, isArabic: false);
        Assert.Equal(18m, updated.Value.DefaultRetailPrice);

        var delete = await service.DeleteProductAsync(create.Value);
        Assert.True(delete.IsSuccess);
        var deleted = await service.GetProductByIdAsync(create.Value, isArabic: false);
        Assert.False(deleted.Value.IsActive);
    }
}
