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
        SalesHistoryService salesHistory)
    {
        Dashboard = new DashboardViewModel(dbFactory, inventoryService, reportService);
        Pos = new PosViewModel(dbFactory, cartService, salesService, productService, customerService, printer);
        SalesHistory = new SalesHistoryViewModel(salesHistory, salesService, printer);
        Products = new ProductsViewModel(productService, codeGen, authService);
        Inventory = new InventoryViewModel(inventoryService);
        Purchasing = new PurchasingViewModel(dbFactory, codeGen, financialPosting);
        Customers = new CustomersViewModel(dbFactory, codeGen, financialPosting);
        Cash = new CashViewModel(dbFactory, financialPosting);

        _currentViewModel = Dashboard;

        NavigateCommand = new RelayCommand(() => { });
        ToggleNavCommand = new RelayCommand(() => IsNavExpanded = !IsNavExpanded);
        ShowDashboardCommand = new AsyncRelayCommand(() => NavigateToAsync(Dashboard, "Dashboard", Dashboard.LoadAsync));
        ShowPosCommand = new AsyncRelayCommand(() => NavigateToAsync(Pos, "POS Register", Pos.LoadAsync));
        ShowSalesHistoryCommand = new AsyncRelayCommand(() => NavigateToAsync(SalesHistory, Loc.Instance["SalesHistory"], SalesHistory.LoadAsync));
        ShowProductsCommand = new AsyncRelayCommand(() => NavigateToAsync(Products, "Products & Catalog", Products.LoadAsync));
        ShowInventoryCommand = new AsyncRelayCommand(() => NavigateToAsync(Inventory, "Inventory & Stock", Inventory.LoadAsync));
        ShowPurchasingCommand = new AsyncRelayCommand(() => NavigateToAsync(Purchasing, "Purchasing & Suppliers", Purchasing.LoadAsync));
        ShowCustomersCommand = new AsyncRelayCommand(() => NavigateToAsync(Customers, "Customers & Credit", Customers.LoadAsync));
        ShowCashCommand = new AsyncRelayCommand(() => NavigateToAsync(Cash, "Cash Sessions & Expenses", Cash.LoadAsync));
        GlobalSearchCommand = new AsyncRelayCommand(RunGlobalSearchAsync);
        ToggleLanguageCommand = new AsyncRelayCommand(ToggleLanguageAsync);

        _ = Dashboard.LoadAsync();
    }

    public ICommand ToggleLanguageCommand { get; }

    private async Task ToggleLanguageAsync()
    {
        Loc.Instance.ToggleLanguage();
        FooterStatus = Loc.Instance["FooterReady"];
        await (CurrentViewModel switch
        {
            DashboardViewModel d => d.LoadAsync(),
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

    public DashboardViewModel Dashboard { get; }
    public PosViewModel Pos { get; }
    public SalesHistoryViewModel SalesHistory { get; }
    public ProductsViewModel Products { get; }
    public InventoryViewModel Inventory { get; }
    public PurchasingViewModel Purchasing { get; }
    public CustomersViewModel Customers { get; }
    public CashViewModel Cash { get; }

    public ViewModelBase CurrentViewModel { get => _currentViewModel; set => SetProperty(ref _currentViewModel, value); }
    public string CurrentModuleTitle { get => _currentModuleTitle; set => SetProperty(ref _currentModuleTitle, value); }
    public string GlobalSearchText { get => _globalSearchText; set => SetProperty(ref _globalSearchText, value); }
    public bool IsNavExpanded { get => _isNavExpanded; set => SetProperty(ref _isNavExpanded, value); }
    public string FooterStatus { get => _footerStatus; set => SetProperty(ref _footerStatus, value); }

    public ICommand NavigateCommand { get; }
    public ICommand ToggleNavCommand { get; }
    public ICommand ShowDashboardCommand { get; }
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
        CurrentViewModel = vm;
        CurrentModuleTitle = title;
        FooterStatus = $"Loading {title}...";
        try
        {
            await loader();
            FooterStatus = $"Connected • {title} ready";
        }
        catch (Exception ex)
        {
            FooterStatus = $"Error: {ex.Message}";
        }
    }

    private async Task RunGlobalSearchAsync()
    {
        if (string.IsNullOrWhiteSpace(GlobalSearchText)) return;
        Products.SearchQuery = GlobalSearchText.Trim();
        await NavigateToAsync(Products, "Products & Catalog", Products.LoadAsync);
    }
}
