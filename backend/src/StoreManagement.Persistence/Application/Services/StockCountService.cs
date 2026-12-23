using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Audit;
using StoreManagement.Domain.Inventory;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Interfaces;

namespace StoreManagement.Persistence.Application.Services;

public sealed record CountItem(long ProductId, string SKU, string Name, string Unit, int Scale, decimal Quantity, byte[]? Version);
public sealed record CountSheet(long WarehouseId, string Warehouse, List<CountItem> Items, Dictionary<long, string[]> Barcodes);
public sealed record CountInput(CountItem Item, decimal Counted);

public sealed class StockCountService(IDbContextFactory<StoreDbContext> factory, IAuthorizationService auth)
{
    public async Task<CountSheet> LoadAsync(bool arabic)
    {
        await auth.EnsureCurrentAsync(AppRole.Manager, nameof(LoadAsync));
        await using var db = await factory.CreateDbContextAsync();
        var warehouse = await db.Warehouses.SingleAsync(w => w.IsDefault && w.IsActive);
        var items = await (from p in db.Products
            where p.IsActive && p.TrackInventory
            join b in db.StockBalances.Where(b => b.WarehouseId == warehouse.Id) on p.Id equals b.ProductId into stock
            from b in stock.DefaultIfEmpty()
            orderby p.SKU
            select new CountItem(p.Id, p.SKU, arabic ? p.NameAr ?? p.Name : p.Name,
                arabic ? p.BaseUnit.NameAr ?? p.BaseUnit.Name : p.BaseUnit.Name, p.BaseUnit.DecimalPlaces,
                b == null ? 0 : b.QuantityBase, b == null ? null : b.RowVersion)).ToListAsync();
        var codes = await db.ProductUnits.Where(u => u.IsActive)
            .SelectMany(u => u.Barcodes.Where(b => b.IsActive).Select(b => new { u.ProductId, b.Barcode })).ToListAsync();
        return new CountSheet(warehouse.Id, arabic ? warehouse.NameAr ?? warehouse.Name : warehouse.Name, items,
            codes.GroupBy(c => c.ProductId).ToDictionary(g => g.Key, g => g.Select(c => c.Barcode).ToArray()));
    }

    public async Task<string> PostAsync(long warehouseId, IReadOnlyList<CountInput> lines, string reason)
    {
        await auth.EnsureCurrentAsync(AppRole.Manager, nameof(PostAsync));
        var ids = lines.Select(l => l.Item.ProductId).Distinct().ToArray();
        if (lines.Count is < 1 or > 100 || ids.Length != lines.Count || reason.Trim().Length is < 1 or > 200)
            throw new ArgumentException("Invalid count");
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await CashDrawer.BeginPostingAsync(db, default);
        if (!await db.Warehouses.AnyAsync(w => w.Id == warehouseId && w.IsActive && w.IsDefault))
            throw new DbUpdateConcurrencyException();
        var products = await db.Products.Where(p => ids.Contains(p.Id) && p.TrackInventory && p.IsActive)
            .Select(p => new { p.Id, p.BaseUnit.DecimalPlaces, Cost = p.ProductUnits.Where(u => u.IsBaseUnit)
                .Select(u => u.DefaultPurchasePrice).FirstOrDefault() }).ToDictionaryAsync(p => p.Id);
        var balances = await db.StockBalances.Where(b => b.WarehouseId == warehouseId && ids.Contains(b.ProductId))
            .ToDictionaryAsync(b => b.ProductId);
        var now = DateTime.UtcNow;
        var document = new StockCountDocument($"CNT-{Guid.NewGuid():N}", warehouseId, now);
        foreach (var line in lines)
        {
            var id = line.Item.ProductId;
            var balance = balances.GetValueOrDefault(id);
            if (!products.TryGetValue(id, out var product) ||
                !(balance?.RowVersion ?? []).SequenceEqual(line.Item.Version ?? []) ||
                line.Item.Quantity != (balance?.QuantityBase ?? 0))
                throw new DbUpdateConcurrencyException();
            if (line.Counted < (balance?.ReservedBase ?? 0) || line.Counted > 999999999999999m ||
                decimal.Round(line.Counted, Math.Min(3, product.DecimalPlaces)) != line.Counted)
                throw new ArgumentException("Invalid count quantity");
            document.AddLine(id, line.Item.Quantity, line.Counted, balance?.AverageCostBase ?? product.Cost ?? 0);
        }
        document.Post(auth.CurrentUserId);
        db.StockCountDocuments.Add(document);
        db.AuditEntries.Add(new AuditEntry("Desktop", "StockCount", document.DocumentNumber, auth.CurrentUserId,
            newValuesJson: JsonSerializer.Serialize(new { Reason = reason.Trim(), Lines = lines.Count })));
        await db.SaveChangesAsync();
        foreach (var line in document.Lines.Where(l => l.VarianceQuantityBase != 0))
        {
            if (!balances.TryGetValue(line.ProductId, out var balance))
            {
                balance = new StockBalance(warehouseId, line.ProductId);
                db.StockBalances.Add(balance);
            }
            balance.ApplyMovement(line.VarianceQuantityBase, line.UnitCostBase, false, now);
            db.StockMovements.Add(new StockMovement(warehouseId, line.ProductId, StockMovementType.StockCountVariance,
                line.VarianceQuantityBase, line.SystemQuantityBase, line.CountedQuantityBase, line.UnitCostBase, document.Id, line.Id));
        }
        await db.SaveChangesAsync();
        if (tx != null) await tx.CommitAsync();
        return document.DocumentNumber;
    }
}
