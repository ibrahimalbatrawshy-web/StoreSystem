using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Domain.Cash;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Desktop.ViewModels;

public sealed class DashboardViewModel : ViewModelBase
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private decimal _todaySalesTotal;
    private int _todayInvoicesCount;
    private int _activeProductsCount;
    private int _lowStockCount;
    private decimal _totalInventoryValue;
    private string _cashSessionStatus = "No Open Session";
    private bool _isLoading;

    public DashboardViewModel(IDbContextFactory<StoreDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
    }

    public decimal TodaySalesTotal { get => _todaySalesTotal; set => SetProperty(ref _todaySalesTotal, value); }
    public int TodayInvoicesCount { get => _todayInvoicesCount; set => SetProperty(ref _todayInvoicesCount, value); }
    public int ActiveProductsCount { get => _activeProductsCount; set => SetProperty(ref _activeProductsCount, value); }
    public int LowStockCount { get => _lowStockCount; set => SetProperty(ref _lowStockCount, value); }
    public decimal TotalInventoryValue { get => _totalInventoryValue; set => SetProperty(ref _totalInventoryValue, value); }
    public string CashSessionStatus { get => _cashSessionStatus; set => SetProperty(ref _cashSessionStatus, value); }
    public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }

    public ObservableCollection<RecentSaleRow> RecentSales { get; } = [];
    public ObservableCollection<LowStockRow> LowStockItems { get; } = [];

    public ICommand RefreshCommand { get; }

    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var todayUtc = DateTime.UtcNow.Date;

            var todaySales = await db.SalesInvoices
                .AsNoTracking()
                .Where(x => x.InvoiceDateUtc >= todayUtc)
                .Select(x => x.GrandTotal)
                .ToListAsync();

            TodaySalesTotal = todaySales.Sum();
            TodayInvoicesCount = todaySales.Count;

            ActiveProductsCount = await db.Products.CountAsync(x => x.IsActive);

            var balances = await (
                from sb in db.StockBalances.AsNoTracking()
                join p in db.Products.AsNoTracking() on sb.ProductId equals p.Id
                join w in db.Warehouses.AsNoTracking() on sb.WarehouseId equals w.Id
                select new
                {
                    p.SKU,
                    p.Name,
                    WarehouseName = w.Name,
                    sb.QuantityBase,
                    sb.AverageCostBase,
                    p.ReorderLevelBaseQuantity
                }).ToListAsync();

            TotalInventoryValue = balances.Sum(x => x.QuantityBase * x.AverageCostBase);

            var lowStock = balances
                .Where(x => x.QuantityBase <= x.ReorderLevelBaseQuantity)
                .OrderBy(x => x.QuantityBase)
                .Take(10)
                .ToList();
            LowStockCount = lowStock.Count;

            LowStockItems.Clear();
            foreach (var item in lowStock)
            {
                LowStockItems.Add(new LowStockRow(item.SKU, item.Name, item.WarehouseName, item.QuantityBase, item.ReorderLevelBaseQuantity));
            }

            var openSession = await db.CashSessions
                .AsNoTracking()
                .Include(x => x.CashRegister)
                .FirstOrDefaultAsync(x => x.Status == StoreManagement.Domain.Cash.CashSessionStatus.Open);

            var isAr = Loc.Instance.IsArabic;
            CashSessionStatus = openSession is null
                ? (isAr ? "مقفول • افتح شيفت من الخزنة" : "Closed • Open a shift in Cash")
                : $"{(isAr ? openSession.CashRegister.NameAr ?? openSession.CashRegister.Name : openSession.CashRegister.Name)} • {(isAr ? "مفتوح" : "Open")} ({openSession.OpeningBalance:N2})";

            var recent = await db.SalesInvoices
                .AsNoTracking()
                .OrderByDescending(x => x.Id)
                .Take(10)
                .Select(x => new
                {
                    x.InvoiceNumber,
                    x.InvoiceDateUtc,
                    x.GrandTotal,
                    x.PaidTotal,
                    Status = x.Status.ToString()
                })
                .ToListAsync();

            RecentSales.Clear();
            foreach (var s in recent)
            {
                RecentSales.Add(new RecentSaleRow(s.InvoiceNumber, s.InvoiceDateUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), s.GrandTotal, s.PaidTotal, s.Status));
            }
        }
        finally
        {
            IsLoading = false;
        }
    }
}

public sealed record RecentSaleRow(string InvoiceNumber, string DateDisplay, decimal GrandTotal, decimal PaidTotal, string Status);
public sealed record LowStockRow(string SKU, string ProductName, string WarehouseName, decimal OnHand, decimal ReorderLevel);
