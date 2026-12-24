using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StoreManagement.Domain.Catalog;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Common;
using StoreManagement.Persistence.Common.Exceptions;

namespace StoreManagement.Persistence.Application.Services;

public sealed partial class ProductService : IProductService
{
    private readonly IAuthorizationService _auth;
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly ILogger<ProductService> _logger;
    private readonly ConcurrentDictionary<string, IReadOnlyList<LookupDto>> _lookupCache = new();

    public ProductService(IDbContextFactory<StoreDbContext> dbFactory, ILogger<ProductService> logger, IAuthorizationService auth)
    {
        _auth = auth;
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<ProductDto>>> GetProductsAsync(string? search = null, int? take = 100, bool isArabic = true)
    {
        _auth.EnsureRole(AppRole.Cashier, nameof(GetProductsAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            var query = db.Products
                .AsNoTracking()
                .Include(x => x.Category)
                .Include(x => x.BaseUnit)
                .Include(x => x.ProductUnits)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(x => x.ProductUnits.Any(u => u.Barcodes.Any(b => b.Barcode.Contains(term))) || x.SKU.Contains(term) || x.Name.Contains(term) || (x.NameAr != null && x.NameAr.Contains(term)));
            }

            query = query.OrderBy(x => x.Name).ThenBy(x => x.Id);
            if (take.HasValue) query = query.Take(take.Value);
            var rows = await query.ToListAsync();

            var productIds = query.Select(r => r.Id);
            var stockByProduct = await db.StockBalances
                .AsNoTracking()
                .Where(sb => productIds.Contains(sb.ProductId))
                .GroupBy(x => x.ProductId)
                .Select(g => new { ProductId = g.Key, Total = g.Sum(x => x.QuantityBase) })
                .ToDictionaryAsync(x => x.ProductId, x => x.Total);

            var plans = await PlansAsync(db, rows.SelectMany(p => p.ProductUnits).Select(u => u.Id).ToArray());
            var result = rows.Select(p =>
            {
                var basePu = p.ProductUnits.FirstOrDefault(x => x.IsBaseUnit) ?? p.ProductUnits.FirstOrDefault();
                stockByProduct.TryGetValue(p.Id, out var onHand);
                return new ProductDto(
                    p.Id,
                    p.SKU,
                    p.Name,
                    p.NameAr,
                    p.CategoryId,
                    isArabic ? (p.Category.NameAr ?? p.Category.Name) : p.Category.Name,
                    p.BaseUnitId,
                    isArabic ? (p.BaseUnit.NameAr ?? p.BaseUnit.Name) : p.BaseUnit.Name,
                    basePu?.Id ?? 0,
                    _auth.IsInRole(AppRole.Manager) ? basePu?.DefaultPurchasePrice ?? 0m : 0m,
                    basePu?.DefaultRetailPrice ?? 0m,
                    onHand,
                    p.IsActive, plans.GetValueOrDefault(basePu?.Id ?? 0),p.BaseUnit.DecimalPlaces);
            }).ToList();

            return Result.Success<IReadOnlyList<ProductDto>>(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading products with search '{Search}'", search);
            return Result.Failure<IReadOnlyList<ProductDto>>(ex.Message);
        }
    }

    public async Task<Result<ProductDto>> GetProductByIdAsync(long id, bool isArabic = true)
    {
        _auth.EnsureRole(AppRole.Manager, nameof(GetProductByIdAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var p = await db.Products
                .AsNoTracking()
                .Include(x => x.Category)
                .Include(x => x.BaseUnit)
                .Include(x => x.ProductUnits)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (p is null)
                return Result.Failure<ProductDto>(new EntityNotFoundException(nameof(Product), id).Message, "NOT_FOUND");

            var basePu = p.ProductUnits.FirstOrDefault(x => x.IsBaseUnit) ?? p.ProductUnits.FirstOrDefault();
            var onHand = await db.StockBalances.AsNoTracking()
                .Where(sb => sb.ProductId == id)
                .SumAsync(sb => (decimal?)sb.QuantityBase) ?? 0m;

            return Result.Success(new ProductDto(
                p.Id,
                p.SKU,
                p.Name,
                p.NameAr,
                p.CategoryId,
                isArabic ? (p.Category.NameAr ?? p.Category.Name) : p.Category.Name,
                p.BaseUnitId,
                isArabic ? (p.BaseUnit.NameAr ?? p.BaseUnit.Name) : p.BaseUnit.Name,
                basePu?.Id ?? 0,
                _auth.IsInRole(AppRole.Manager) ? basePu?.DefaultPurchasePrice ?? 0m : 0m,
                basePu?.DefaultRetailPrice ?? 0m,
                onHand,
                p.IsActive));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading product {ProductId}", id);
            return Result.Failure<ProductDto>(ex.Message);
        }
    }

    public async Task<Result<ProductDto?>> FindByBarcodeOrSkuAsync(string term, bool isArabic = true)
    {
        _auth.EnsureRole(AppRole.Cashier, nameof(FindByBarcodeOrSkuAsync));
        if (string.IsNullOrWhiteSpace(term))
            return Result.Success<ProductDto?>(null);

        try
        {
            var trimmed = term.Trim();
            await using var db = await _dbFactory.CreateDbContextAsync();

            var pu = await db.ProductUnits
                .AsNoTracking()
                .Include(x => x.Product).ThenInclude(p => p.Category)
                .Include(x => x.Unit)
                .Include(x => x.Barcodes)
                .Where(x => x.IsActive && x.Product.IsActive &&
                            (x.Barcodes.Any(b => b.Barcode == trimmed) ||
                             x.Product.SKU == trimmed ||
                             x.Product.Name.Contains(trimmed) ||
                             (x.Product.NameAr != null && x.Product.NameAr.Contains(trimmed))))
                .OrderByDescending(x => x.Barcodes.Any(b => b.Barcode == trimmed))
                .ThenByDescending(x => x.Product.SKU == trimmed)
                .FirstOrDefaultAsync();

            if (pu is null)
                return Result.Success<ProductDto?>(null);

            var onHand = await db.StockBalances.AsNoTracking()
                .Where(sb => sb.ProductId == pu.ProductId)
                .SumAsync(sb => (decimal?)sb.QuantityBase) ?? 0m;

            return Result.Success<ProductDto?>(new ProductDto(
                pu.ProductId,
                pu.Product.SKU,
                pu.Product.Name,
                pu.Product.NameAr,
                pu.Product.CategoryId,
                isArabic ? (pu.Product.Category.NameAr ?? pu.Product.Category.Name) : pu.Product.Category.Name,
                pu.UnitId,
                isArabic ? (pu.Unit.NameAr ?? pu.Unit.Name) : pu.Unit.Name,
                pu.Id,
                _auth.IsInRole(AppRole.Manager) ? pu.DefaultPurchasePrice ?? 0m : 0m,
                pu.DefaultRetailPrice ?? 0m,
                onHand,
                pu.Product.IsActive, (await PlansAsync(db,[pu.Id])).GetValueOrDefault(pu.Id),pu.Unit.DecimalPlaces));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching product '{Term}'", term);
            return Result.Failure<ProductDto?>(ex.Message);
        }
    }

    public async Task<Result<IReadOnlyList<LookupDto>>> GetCategoriesCachedAsync(bool isArabic = true, bool forceRefresh = false)
    {
        _auth.EnsureRole(AppRole.Manager, nameof(GetCategoriesCachedAsync));
        var key = $"cat:{isArabic}";
        if (!forceRefresh && _lookupCache.TryGetValue(key, out var cached))
            return Result.Success(cached);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var list = await db.Categories.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
                .Select(x => new LookupDto(x.Id, isArabic ? (x.NameAr ?? x.Name) : x.Name, x.Code))
                .ToListAsync();
            _lookupCache[key] = list;
            return Result.Success<IReadOnlyList<LookupDto>>(list);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading categories");
            return Result.Failure<IReadOnlyList<LookupDto>>(ex.Message);
        }
    }

    public async Task<Result<IReadOnlyList<LookupDto>>> GetUnitsCachedAsync(bool isArabic = true, bool forceRefresh = false)
    {
        _auth.EnsureRole(AppRole.Manager, nameof(GetUnitsCachedAsync));
        var key = $"unit:{isArabic}";
        if (!forceRefresh && _lookupCache.TryGetValue(key, out var cached))
            return Result.Success(cached);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var list = await db.Units.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
                .Select(x => new LookupDto(x.Id, isArabic ? (x.NameAr ?? x.Name) : x.Name, x.Code))
                .ToListAsync();
            _lookupCache[key] = list;
            return Result.Success<IReadOnlyList<LookupDto>>(list);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading units");
            return Result.Failure<IReadOnlyList<LookupDto>>(ex.Message);
        }
    }

    public async Task<Result<long>> CreateProductAsync(CreateProductRequest request)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(CreateProductAsync));
        if (string.IsNullOrWhiteSpace(request.SKU) || string.IsNullOrWhiteSpace(request.Name))
            return Result.Failure<long>("SKU and Product Name are required.", "VALIDATION_ERROR");

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            var skuTrimmed = request.SKU.Trim();
            if (await db.Products.AnyAsync(p => p.SKU == skuTrimmed) || await db.ProductBarcodes.AnyAsync(b => b.Barcode == skuTrimmed))
                return Result.Failure<long>($"SKU '{skuTrimmed}' already exists.", "DUPLICATE_SKU");

            var category = await db.Categories.FirstOrDefaultAsync(x => x.Id == request.CategoryId);
            if (category is null)
                return Result.Failure<long>(new EntityNotFoundException(nameof(Category), request.CategoryId).Message, "NOT_FOUND");

            var unit = await db.Units.FirstOrDefaultAsync(x => x.Id == request.BaseUnitId);
            if (unit is null)
                return Result.Failure<long>(new EntityNotFoundException(nameof(Unit), request.BaseUnitId).Message, "NOT_FOUND");

            var product = new Product(skuTrimmed, request.Name.Trim(), category, unit);
            var baseUnit = product.ProductUnits.Single();
            baseUnit.SetDefaultPrices(
                request.PurchasePrice > 0 ? request.PurchasePrice : null,
                request.RetailPrice > 0 ? request.RetailPrice : null);

            if (!string.IsNullOrWhiteSpace(request.Barcode))
                product.AddBarcode(baseUnit, request.Barcode.Trim(), BarcodeType.Ean13, isPrimary: true);

            db.Products.Add(product);
            db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "CreateProduct", product.SKU, _auth.CurrentUserId));
            await db.SaveChangesAsync();

            _logger.LogInformation("Created product {ProductId} SKU={SKU}", product.Id, product.SKU);
            return Result.Success(product.Id);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Concurrency conflict creating product {SKU}", request.SKU);
            return Result.Failure<long>(new ConcurrencyConflictException(nameof(Product), ex).Message, "CONCURRENCY_CONFLICT");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating product {SKU}", request.SKU);
            return Result.Failure<long>(ex.Message);
        }
    }

    public async Task<Result> UpdateProductAsync(UpdateProductRequest request)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(UpdateProductAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var product = await db.Products.Include(p => p.ProductUnits).FirstOrDefaultAsync(p => p.Id == request.Id);
            if (product is null)
                return Result.Failure(new EntityNotFoundException(nameof(Product), request.Id).Message, "NOT_FOUND");

            var basePu = product.ProductUnits.FirstOrDefault(x => x.IsBaseUnit) ?? product.ProductUnits.FirstOrDefault();
            if (basePu is not null && (request.PurchasePrice.HasValue || request.RetailPrice.HasValue))
                basePu.SetDefaultPrices(request.PurchasePrice ?? basePu.DefaultPurchasePrice, request.RetailPrice ?? basePu.DefaultRetailPrice);

            if (request.IsActive == false)
                product.Deactivate();
            db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "UpdateProduct", product.SKU, _auth.CurrentUserId));

            await db.SaveChangesAsync();
            _logger.LogInformation("Updated product {ProductId}", product.Id);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Concurrency conflict updating product {ProductId}", request.Id);
            return Result.Failure(new ConcurrencyConflictException(nameof(Product), ex).Message, "CONCURRENCY_CONFLICT");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating product {ProductId}", request.Id);
            return Result.Failure(ex.Message);
        }
    }

    public async Task<Result> DeleteProductAsync(long id)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(DeleteProductAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product is null)
                return Result.Failure(new EntityNotFoundException(nameof(Product), id).Message, "NOT_FOUND");

            product.Deactivate();
            db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "DeleteProduct", product.SKU, _auth.CurrentUserId));
            await db.SaveChangesAsync();
            _logger.LogInformation("Deactivated product {ProductId}", id);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            return Result.Failure(new ConcurrencyConflictException(nameof(Product), ex).Message, "CONCURRENCY_CONFLICT");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deactivating product {ProductId}", id);
            return Result.Failure(ex.Message);
        }
    }
}
