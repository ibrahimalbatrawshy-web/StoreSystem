using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop.ViewModels;

public sealed class DashboardViewModel : ViewModelBase
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly IInventoryService _inventoryService;
    private readonly IReportService _reportService;
    private decimal _todaySalesTotal;
    private decimal _todayReturns;
    private decimal _todayNetSales;
    private int _todayInvoicesCount;
    private int _activeProductsCount;
    private int _lowStockCount;
    private decimal _totalInventoryValue;
    private decimal _todayExpenses;
    private decimal _totalReceivables;
    private decimal _totalPayables;
    private string _cashSessionStatus = "No Open Session";
    private bool _isLoading;
    private string _loadError = string.Empty;

    public DashboardViewModel(
        IDbContextFactory<StoreDbContext> dbFactory,
        IInventoryService inventoryService,
        IReportService reportService)
    {
        _dbFactory = dbFactory;
        _inventoryService = inventoryService;
        _reportService = reportService;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
    }

    public decimal TodaySalesTotal { get => _todaySalesTotal; set => SetProperty(ref _todaySalesTotal, value); }
    public decimal TodayReturns { get => _todayReturns; private set => SetProperty(ref _todayReturns, value); }
    public decimal TodayNetSales { get => _todayNetSales; private set => SetProperty(ref _todayNetSales, value); }
    public int TodayInvoicesCount { get => _todayInvoicesCount; set => SetProperty(ref _todayInvoicesCount, value); }
    public int ActiveProductsCount { get => _activeProductsCount; set => SetProperty(ref _activeProductsCount, value); }
    public int LowStockCount { get => _lowStockCount; set => SetProperty(ref _lowStockCount, value); }
    public decimal TotalInventoryValue { get => _totalInventoryValue; set => SetProperty(ref _totalInventoryValue, value); }
    public decimal TodayExpenses { get => _todayExpenses; set => SetProperty(ref _todayExpenses, value); }
    public decimal TotalReceivables { get => _totalReceivables; set => SetProperty(ref _totalReceivables, value); }
    public decimal TotalPayables { get => _totalPayables; set => SetProperty(ref _totalPayables, value); }
    public string CashSessionStatus { get => _cashSessionStatus; set => SetProperty(ref _cashSessionStatus, value); }
    public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }
    public string LoadError { get => _loadError; private set => SetProperty(ref _loadError, value); }

    public ObservableCollection<RecentSaleRow> RecentSales { get; } = [];
    public ObservableCollection<LowStockRow> LowStockItems { get; } = [];

    public ICommand RefreshCommand { get; }

    public async Task LoadAsync()
    {
        IsLoading = true;
        LoadError = string.Empty;
        try
        {
            var reportRes = await _reportService.GetDailyReportAsync(DateTime.Now);
            if (reportRes.IsSuccess)
            {
                var r = reportRes.Value;
                TodaySalesTotal = r.TotalSales;
                TodayReturns = r.TotalReturns;
                TodayNetSales = r.TotalSales - r.TotalReturns;
                TodayInvoicesCount = r.SalesCount;
                TodayExpenses = r.TotalExpenses;
                TotalReceivables = r.TotalCustomerReceivables;
                TotalPayables = r.TotalSupplierPayables;
            }

            var invValRes = await _inventoryService.GetTotalInventoryValueAsync();
            if (invValRes.IsSuccess)
                TotalInventoryValue = invValRes.Value;

            var lowRes = await _inventoryService.GetLowStockItemsAsync(Loc.Instance.IsArabic);
            if (lowRes.IsSuccess)
            {
                LowStockCount = lowRes.Value.Count;
                LowStockItems.Clear();
                foreach (var item in lowRes.Value)
                    LowStockItems.Add(new LowStockRow(item.SKU, item.ProductName, item.WarehouseName, item.OnHand - item.Reserved, item.ReorderLevel));
            }

            await using var db = await _dbFactory.CreateDbContextAsync();
            ActiveProductsCount = await db.Products.CountAsync(p => p.IsActive);

            var openSession = await CashDrawer.OpenSessions(db)
                .AsNoTracking()
                .Include(x => x.CashRegister)
                .SingleOrDefaultAsync();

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
                    x.Status
                })
                .ToListAsync();

            RecentSales.Clear();
            foreach (var s in recent)
                RecentSales.Add(new RecentSaleRow(s.InvoiceNumber, s.InvoiceDateUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                    s.GrandTotal, s.PaidTotal, Loc.Instance[$"Document{s.Status}"]));

            if (reportRes.IsFailure || invValRes.IsFailure || lowRes.IsFailure)
                LoadError = Loc.Instance["DashboardIncomplete"];
        }
        catch (Exception)
        {
            LoadError = Loc.Instance["DashboardIncomplete"];
        }
        finally
        {
            IsLoading = false;
        }
    }
}

public sealed record RecentSaleRow(string InvoiceNumber, string DateDisplay, decimal GrandTotal, decimal PaidTotal, string Status);
public sealed record LowStockRow(string SKU, string ProductName, string WarehouseName, decimal Quantity, decimal ReorderLevel);
