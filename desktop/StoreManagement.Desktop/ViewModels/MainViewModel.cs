using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.Services;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly IAuthorizationService _auth;
    private readonly string _databaseLabel;
    private string ConnectedStatus => $"{Loc.Instance["FooterReady"]} • {_databaseLabel}";
    public bool IsManager => _auth.IsInRole(AppRole.Manager);
    public bool IsCashier => !IsManager;
    public string UserName => _auth.CurrentUserName;

    private ViewModelBase _currentViewModel;
    private string _currentModuleTitle = "Dashboard";
    private string _globalSearchText = string.Empty;
    private bool _isNavExpanded = true;
    private string _footerStatus = Loc.Instance["FooterReady"];

    public MainViewModel(
        IDbContextFactory<StoreDbContext> dbFactory,
        CodeGeneratorService codeGen,
        ReceiptPrintService printer,
        IProductService productService,
        ICartService cartService,
        ISalesService salesService,
        ICustomerService customerService,
        IInventoryService inventoryService,
        IReportService reportService,
        IAuthorizationService authService,
        FinancialPostingService financialPosting,
        SalesHistoryService salesHistory,
        SalesAnalyticsService salesAnalytics)
    {
        _auth = authService;
        _auth.EnsureRole(AppRole.Cashier, "OpenDesktop");
        using (var db = dbFactory.CreateDbContext())
        {
            var connection = db.Database.GetDbConnection();
            _databaseLabel = IsManager ? $"{connection.DataSource} / {connection.Database}" : connection.Database;
        }
        Pos = new PosViewModel(dbFactory, cartService, salesService, productService, customerService, printer, _auth);
        SalesHistory = new SalesHistoryViewModel(salesHistory, salesService, printer);
        if (IsManager)
        {
            Dashboard = new DashboardViewModel(dbFactory, inventoryService, reportService);
            Analytics = new SalesAnalyticsViewModel(salesAnalytics);
            Products = new ProductsViewModel(productService, codeGen, authService);
            Inventory = new InventoryViewModel(inventoryService, new StockCountService(dbFactory, _auth));
            Purchasing = new PurchasingViewModel(dbFactory, codeGen, financialPosting, _auth);
            Customers = new CustomersViewModel(dbFactory, codeGen, financialPosting, _auth);
            Cash = new CashViewModel(dbFactory, financialPosting);
        }
        _currentViewModel = IsManager ? Dashboard! : Pos;
        _currentModuleTitle = IsManager ? Loc.Instance["NavDashboard"] : Loc.Instance["NavPos"];

        NavigateCommand = new RelayCommand(() => { });
        ToggleNavCommand = new RelayCommand(() => IsNavExpanded = !IsNavExpanded);
        ShowDashboardCommand = new AsyncRelayCommand(() => NavigateToAsync(Dashboard!, "Dashboard", Dashboard!.LoadAsync), () => IsManager);
        ShowAnalyticsCommand = new AsyncRelayCommand(() => NavigateToAsync(Analytics!, Loc.Instance["AnalyticsTitle"], Analytics!.LoadAsync), () => IsManager);
        ShowPosCommand = new AsyncRelayCommand(() => NavigateToAsync(Pos, "POS Register", Pos.LoadAsync));
        ShowSalesHistoryCommand = new AsyncRelayCommand(() => NavigateToAsync(SalesHistory, Loc.Instance["SalesHistory"], SalesHistory.LoadAsync));
        ShowProductsCommand = new AsyncRelayCommand(() => NavigateToAsync(Products!, "Products & Catalog", Products!.LoadAsync), () => IsManager);
        ShowInventoryCommand = new AsyncRelayCommand(() => NavigateToAsync(Inventory!, "Inventory & Stock", Inventory!.LoadAsync), () => IsManager);
        ShowPurchasingCommand = new AsyncRelayCommand(() => NavigateToAsync(Purchasing!, "Purchasing & Suppliers", Purchasing!.LoadAsync), () => IsManager);
        ShowCustomersCommand = new AsyncRelayCommand(() => NavigateToAsync(Customers!, Loc.Instance["NavCustomers"], Customers!.LoadAsync), () => IsManager);
        ShowCashCommand = new AsyncRelayCommand(() => NavigateToAsync(Cash!, "Cash Sessions & Expenses", Cash!.LoadAsync), () => IsManager);
        GlobalSearchCommand = new AsyncRelayCommand(RunGlobalSearchAsync, () => IsManager);
        ToggleLanguageCommand = new AsyncRelayCommand(ToggleLanguageAsync);

        _ = NavigateToAsync(CurrentViewModel, CurrentModuleTitle, IsManager ? Dashboard!.LoadAsync : Pos.LoadAsync);
    }

    public ICommand ToggleLanguageCommand { get; }

    private async Task ToggleLanguageAsync()
    {
        Loc.Instance.ToggleLanguage();
        if (CurrentViewModel == Customers) CurrentModuleTitle = Loc.Instance["NavCustomers"];
        FooterStatus = ConnectedStatus;
        await (CurrentViewModel switch
        {
            DashboardViewModel d => d.LoadAsync(),
            SalesAnalyticsViewModel a => a.LoadAsync(),
            PosViewModel p => p.LoadAsync(),
            SalesHistoryViewModel h => h.LoadAsync(),
            ProductsViewModel pr => pr.LoadAsync(),
            InventoryViewModel i => i.LoadAsync(),
            PurchasingViewModel pu => pu.LoadAsync(),
            CustomersViewModel c => c.LoadAsync(),
            CashViewModel ca => ca.LoadAsync(),
            _ => Task.CompletedTask
        });
    }

    private DashboardViewModel? Dashboard { get; }
    private SalesAnalyticsViewModel? Analytics { get; }
    public PosViewModel Pos { get; }
    public SalesHistoryViewModel SalesHistory { get; }
    private ProductsViewModel? Products { get; }
    private InventoryViewModel? Inventory { get; }
    private PurchasingViewModel? Purchasing { get; }
    private CustomersViewModel? Customers { get; }
    private CashViewModel? Cash { get; }

    public ViewModelBase CurrentViewModel { get => _currentViewModel; private set => SetProperty(ref _currentViewModel, value); }
    public string CurrentModuleTitle { get => _currentModuleTitle; set => SetProperty(ref _currentModuleTitle, value); }
    public string GlobalSearchText { get => _globalSearchText; set => SetProperty(ref _globalSearchText, value); }
    public bool IsNavExpanded { get => _isNavExpanded; set => SetProperty(ref _isNavExpanded, value); }
    public string FooterStatus { get => _footerStatus; set => SetProperty(ref _footerStatus, value); }

    public ICommand NavigateCommand { get; }
    public ICommand ToggleNavCommand { get; }
    public ICommand ShowDashboardCommand { get; }
    public ICommand ShowAnalyticsCommand { get; }
    public ICommand ShowPosCommand { get; }
    public ICommand ShowSalesHistoryCommand { get; }
    public ICommand ShowProductsCommand { get; }
    public ICommand ShowInventoryCommand { get; }
    public ICommand ShowPurchasingCommand { get; }
    public ICommand ShowCustomersCommand { get; }
    public ICommand ShowCashCommand { get; }
    public ICommand GlobalSearchCommand { get; }

    private async Task NavigateToAsync(ViewModelBase vm, string title, Func<Task> loader)
    {
        if (!_auth.IsInRole(AppRole.Cashier) || (!IsManager && vm != Pos && vm != SalesHistory)) return;
        CurrentViewModel = vm;
        CurrentModuleTitle = title;
        FooterStatus = Loc.Instance.IsArabic ? "جاري التحميل…" : "Loading…";
        try
        {
            await loader();
            if (CurrentViewModel == vm) FooterStatus = ConnectedStatus;
        }
        catch (Exception ex)
        {
            if (CurrentViewModel == vm) FooterStatus = Loc.Instance.IsArabic ? $"تعذر التحميل • {ex.Message}" : $"Error: {ex.Message}";
        }
    }

    private async Task RunGlobalSearchAsync()
    {
        if (!IsManager || Products == null || string.IsNullOrWhiteSpace(GlobalSearchText)) return;
        Products.SearchQuery = GlobalSearchText.Trim();
        await NavigateToAsync(Products!, "Products & Catalog", Products.LoadAsync);
    }
}
