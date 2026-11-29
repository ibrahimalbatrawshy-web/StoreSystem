using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.Services;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Desktop.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private ViewModelBase _currentViewModel;
    private string _currentModuleTitle = "Dashboard";
    private string _globalSearchText = string.Empty;
    private bool _isNavExpanded = true;
    private string _footerStatus = Loc.Instance["FooterReady"];

    public MainViewModel(IDbContextFactory<StoreDbContext> dbFactory, CodeGeneratorService codeGen)
    {
        Dashboard = new DashboardViewModel(dbFactory);
        Pos = new PosViewModel(dbFactory, codeGen);
        Products = new ProductsViewModel(dbFactory, codeGen);
        Inventory = new InventoryViewModel(dbFactory);
        Purchasing = new PurchasingViewModel(dbFactory, codeGen);
        Customers = new CustomersViewModel(dbFactory, codeGen);
        Cash = new CashViewModel(dbFactory, codeGen);

        _currentViewModel = Dashboard;

        NavigateCommand = new RelayCommand(() => { });
        ToggleNavCommand = new RelayCommand(() => IsNavExpanded = !IsNavExpanded);
        ShowDashboardCommand = new AsyncRelayCommand(() => NavigateToAsync(Dashboard, "Dashboard", Dashboard.LoadAsync));
        ShowPosCommand = new AsyncRelayCommand(() => NavigateToAsync(Pos, "POS Register", Pos.LoadAsync));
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
