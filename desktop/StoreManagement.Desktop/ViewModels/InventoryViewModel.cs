using System.Collections.ObjectModel;
using System.Windows.Input;
using StoreManagement.Desktop.Localization;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop.ViewModels;

public sealed class InventoryViewModel : ViewModelBase
{
    private readonly IInventoryService _inventoryService;

    public StockCountService Counts { get; }
    public InventoryViewModel(IInventoryService inventoryService, StockCountService counts)
    {
        Counts = counts;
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
                    MovementLabel(m.MovementType),
                    m.Quantity,
                    m.Before,
                    m.After,
                    m.UnitCost,
                    m.MovementAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm")));
        }
    }

    private static string MovementLabel(string type)
    {
        var ar = Loc.Instance.IsArabic;
        return type switch
        {
            "PurchaseReceipt" => ar ? "استلام بضاعة" : "Purchase receipt",
            "Sale" => ar ? "بيع" : "Sale",
            "SalesReturn" => ar ? "مرتجع بيع" : "Sales return",
            "PurchaseReturn" => ar ? "مرتجع شراء" : "Purchase return",
            "Adjustment" => ar ? "تسوية" : "Adjustment",
            "StockCountVariance" => ar ? "فرق جرد" : "Count variance",
            "Transfer" => ar ? "تحويل مخزني" : "Warehouse transfer",
            "Reversal" => ar ? "عكس حركة" : "Reversal",
            _ => type
        };
    }
}

public sealed record StockBalanceRow(string SKU, string ProductName, string Warehouse, decimal OnHand, decimal Reserved, decimal AvgCost, decimal TotalValue)
{
    public decimal Available => OnHand - Reserved;
}
public sealed record StockMovementRow(string ProductName, string Type, decimal Qty, decimal Before, decimal After, decimal UnitCost, string DateDisplay);
