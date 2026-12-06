using System.Collections.ObjectModel;
using System.Windows.Input;
using StoreManagement.Persistence.Application.Interfaces;

namespace StoreManagement.Desktop.ViewModels;

public sealed class InventoryViewModel : ViewModelBase
{
    private readonly IInventoryService _inventoryService;

    public InventoryViewModel(IInventoryService inventoryService)
    {
        _inventoryService = inventoryService;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
    }

    public ObservableCollection<StockBalanceRow> Balances { get; } = [];
    public ObservableCollection<StockMovementRow> Movements { get; } = [];
    public ICommand RefreshCommand { get; }

    public async Task LoadAsync()
    {
        var balRes = await _inventoryService.GetBalancesAsync();
        if (balRes.IsSuccess)
        {
            Balances.Clear();
            foreach (var b in balRes.Value)
                Balances.Add(new StockBalanceRow(b.SKU, b.ProductName, b.WarehouseName, b.OnHand, b.Reserved, b.AverageCost, b.TotalValue));
        }

        var movRes = await _inventoryService.GetRecentMovementsAsync(50);
        if (movRes.IsSuccess)
        {
            Movements.Clear();
            foreach (var m in movRes.Value)
                Movements.Add(new StockMovementRow(
                    m.ProductName,
                    m.MovementType,
                    m.Quantity,
                    m.Before,
                    m.After,
                    m.UnitCost,
                    m.MovementAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm")));
        }
    }
}

public sealed record StockBalanceRow(string SKU, string ProductName, string Warehouse, decimal OnHand, decimal Reserved, decimal AvgCost, decimal TotalValue)
{
    public decimal Available => OnHand - Reserved;
}
public sealed record StockMovementRow(string ProductName, string Type, decimal Qty, decimal Before, decimal After, decimal UnitCost, string DateDisplay);
