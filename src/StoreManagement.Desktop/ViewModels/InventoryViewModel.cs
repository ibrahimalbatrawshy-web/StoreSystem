using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Desktop.ViewModels;

public sealed class InventoryViewModel : ViewModelBase
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;

    public InventoryViewModel(IDbContextFactory<StoreDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
    }

    public ObservableCollection<StockBalanceRow> Balances { get; } = [];
    public ObservableCollection<StockMovementRow> Movements { get; } = [];
    public ICommand RefreshCommand { get; }

    public async Task LoadAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var balances = await (
            from sb in db.StockBalances.AsNoTracking()
            join p in db.Products.AsNoTracking() on sb.ProductId equals p.Id
            join w in db.Warehouses.AsNoTracking() on sb.WarehouseId equals w.Id
            orderby p.Name
            select new StockBalanceRow(
                p.SKU,
                p.Name,
                w.Name,
                sb.QuantityBase,
                sb.ReservedBase,
                sb.AverageCostBase,
                sb.QuantityBase * sb.AverageCostBase)).ToListAsync();

        Balances.Clear();
        foreach (var b in balances) Balances.Add(b);

        var movements = await (
            from m in db.StockMovements.AsNoTracking()
            join p in db.Products.AsNoTracking() on m.ProductId equals p.Id
            orderby m.Id descending
            select new
            {
                p.Name,
                MovementType = m.MovementType.ToString(),
                m.QuantityBase,
                m.QuantityBeforeBase,
                m.QuantityAfterBase,
                m.UnitCostBase,
                m.MovementAtUtc
            }).Take(50).ToListAsync();

        Movements.Clear();
        foreach (var m in movements)
        {
            Movements.Add(new StockMovementRow(
                m.Name,
                m.MovementType,
                m.QuantityBase,
                m.QuantityBeforeBase,
                m.QuantityAfterBase,
                m.UnitCostBase ?? 0m,
                m.MovementAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm")));
        }
    }
}

public sealed record StockBalanceRow(string SKU, string ProductName, string Warehouse, decimal OnHand, decimal Reserved, decimal AvgCost, decimal TotalValue);
public sealed record StockMovementRow(string ProductName, string Type, decimal Qty, decimal Before, decimal After, decimal UnitCost, string DateDisplay);
