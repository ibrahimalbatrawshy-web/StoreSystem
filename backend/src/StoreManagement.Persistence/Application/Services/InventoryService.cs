using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Common;

namespace StoreManagement.Persistence.Application.Services;

public sealed class InventoryService : IInventoryService
{
    private readonly IAuthorizationService _auth;
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly ILogger<InventoryService> _logger;
    private readonly ConcurrentDictionary<string, IReadOnlyList<LookupDto>> _warehouseCache = new();

    public InventoryService(IDbContextFactory<StoreDbContext> dbFactory, ILogger<InventoryService> logger, IAuthorizationService auth)
    {
        _auth = auth;
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<StockBalanceDto>>> GetBalancesAsync(long? warehouseId = null)
    {
        _auth.EnsureRole(AppRole.Manager, nameof(GetBalancesAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            var query =
                from sb in db.StockBalances.AsNoTracking()
                join p in db.Products.AsNoTracking() on sb.ProductId equals p.Id
                join w in db.Warehouses.AsNoTracking() on sb.WarehouseId equals w.Id
                where !warehouseId.HasValue || sb.WarehouseId == warehouseId.Value
                orderby p.Name
                select new StockBalanceDto(
                    sb.WarehouseId,
                    sb.ProductId,
                    p.SKU,
                    p.Name,
                    w.Name,
                    sb.QuantityBase,
                    sb.ReservedBase,
                    sb.AverageCostBase,
                    sb.QuantityBase * sb.AverageCostBase,
                    p.ReorderLevelBaseQuantity);

            var list = await query.ToListAsync();
            return Result.Success<IReadOnlyList<StockBalanceDto>>(list);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading stock balances");
            return Result.Failure<IReadOnlyList<StockBalanceDto>>(ex.Message);
        }
    }

    public async Task<Result<IReadOnlyList<StockMovementDto>>> GetRecentMovementsAsync(int take = 50)
    {
        _auth.EnsureRole(AppRole.Manager, nameof(GetRecentMovementsAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var rows = await (
                from m in db.StockMovements.AsNoTracking()
                join p in db.Products.AsNoTracking() on m.ProductId equals p.Id
                orderby m.Id descending
                select new StockMovementDto(
                    p.Name,
                    m.MovementType.ToString(),
                    m.QuantityBase,
                    m.QuantityBeforeBase,
                    m.QuantityAfterBase,
                    m.UnitCostBase ?? 0m,
                    m.MovementAtUtc))
                .Take(take)
                .ToListAsync();

            return Result.Success<IReadOnlyList<StockMovementDto>>(rows);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading stock movements");
            return Result.Failure<IReadOnlyList<StockMovementDto>>(ex.Message);
        }
    }

    public async Task<Result<decimal>> GetTotalInventoryValueAsync()
    {
        _auth.EnsureRole(AppRole.Manager, nameof(GetTotalInventoryValueAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var value = await db.StockBalances.AsNoTracking()
                .SumAsync(sb => (decimal?)(sb.QuantityBase * sb.AverageCostBase)) ?? 0m;
            return Result.Success(value);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating total inventory value");
            return Result.Failure<decimal>(ex.Message);
        }
    }

    public async Task<Result<IReadOnlyList<StockBalanceDto>>> GetLowStockItemsAsync(bool isArabic = false)
    {
        _auth.EnsureRole(AppRole.Manager, nameof(GetLowStockItemsAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var low = await (
                from p in db.Products.AsNoTracking()
                from w in db.Warehouses.AsNoTracking()
                join balance in db.StockBalances.AsNoTracking()
                    on new { ProductId = p.Id, WarehouseId = w.Id } equals new { balance.ProductId, balance.WarehouseId } into balances
                from sb in balances.DefaultIfEmpty()
                where p.IsActive && p.TrackInventory && w.IsActive && (w.IsDefault || sb != null)
                let onHand = sb == null ? 0m : sb.QuantityBase
                let reserved = sb == null ? 0m : sb.ReservedBase
                let cost = sb == null ? 0m : sb.AverageCostBase
                where onHand - reserved <= p.ReorderLevelBaseQuantity
                orderby onHand - reserved, p.SKU, w.Id
                select new StockBalanceDto(
                    w.Id,
                    p.Id,
                    p.SKU,
                    isArabic ? p.NameAr ?? p.Name : p.Name,
                    isArabic ? w.NameAr ?? w.Name : w.Name,
                    onHand,
                    reserved,
                    cost,
                    onHand * cost,
                    p.ReorderLevelBaseQuantity))
                .ToListAsync();

            return Result.Success<IReadOnlyList<StockBalanceDto>>(low);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading low stock items");
            return Result.Failure<IReadOnlyList<StockBalanceDto>>(ex.Message);
        }
    }

    public async Task<Result<IReadOnlyList<LookupDto>>> GetWarehousesCachedAsync(bool forceRefresh = false)
    {
        _auth.EnsureRole(AppRole.Manager, nameof(GetWarehousesCachedAsync));
        const string key = "warehouses";
        if (!forceRefresh && _warehouseCache.TryGetValue(key, out var cached))
            return Result.Success(cached);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var list = await db.Warehouses.AsNoTracking()
                .Where(w => w.IsActive)
                .OrderBy(w => w.Name)
                .Select(w => new LookupDto(w.Id, w.Name, w.Code))
                .ToListAsync();
            _warehouseCache[key] = list;
            return Result.Success<IReadOnlyList<LookupDto>>(list);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading warehouses");
            return Result.Failure<IReadOnlyList<LookupDto>>(ex.Message);
        }
    }
}
