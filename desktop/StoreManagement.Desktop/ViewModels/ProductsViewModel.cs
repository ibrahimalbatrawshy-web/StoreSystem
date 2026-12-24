using System.Collections.ObjectModel;
using System.Windows.Input;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.Services;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Interfaces;

namespace StoreManagement.Desktop.ViewModels;

public sealed class ProductsViewModel : ViewModelBase
{
    private readonly IProductService _productService;
    private readonly CodeGeneratorService _codeGen;
    private readonly IAuthorizationService _auth;
    private string _searchQuery = string.Empty;
    private int _loadVersion;
    private bool _isNewFormOpen;
    private string _newSku = string.Empty;
    private string _newName = string.Empty;
    private string _newBarcode = string.Empty;
    private decimal _newRetailPrice;
    private decimal _newPurchasePrice;
    private LookupOption? _selectedCategory;
    private LookupOption? _selectedUnit;
    private string _statusMessage = string.Empty;

    public ProductsViewModel(
        IProductService productService,
        CodeGeneratorService codeGen,
        IAuthorizationService auth)
    {
        _productService = productService;
        _codeGen = codeGen;
        _auth = auth;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        OpenNewFormCommand = new AsyncRelayCommand(OpenNewFormAsync);
        CancelNewFormCommand = new RelayCommand(() => IsNewFormOpen = false);
        SaveNewProductCommand = new AsyncRelayCommand(SaveNewProductAsync);
        GenerateSkuCommand = new AsyncRelayCommand(GenerateSkuAsync);
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
                _ = LoadAsync();
        }
    }

    public bool IsNewFormOpen { get => _isNewFormOpen; set => SetProperty(ref _isNewFormOpen, value); }
    public string NewSku { get => _newSku; set => SetProperty(ref _newSku, value); }
    public string NewName { get => _newName; set => SetProperty(ref _newName, value); }
    public string NewBarcode { get => _newBarcode; set => SetProperty(ref _newBarcode, value); }
    public decimal NewRetailPrice { get => _newRetailPrice; set => SetProperty(ref _newRetailPrice, value); }
    public decimal NewPurchasePrice { get => _newPurchasePrice; set => SetProperty(ref _newPurchasePrice, value); }
    public LookupOption? SelectedCategory { get => _selectedCategory; set => SetProperty(ref _selectedCategory, value); }
    public LookupOption? SelectedUnit { get => _selectedUnit; set => SetProperty(ref _selectedUnit, value); }
    public string StatusMessage { get => _statusMessage; set => SetProperty(ref _statusMessage, value); }

    public ObservableCollection<ProductListRow> Products { get; } = [];
    public ObservableCollection<LookupOption> Categories { get; } = [];
    public ObservableCollection<LookupOption> Units { get; } = [];

    public string OfferLabel => Loc.Instance.IsArabic ? "الجملة والعروض والباركود" : "Wholesale, offers & barcodes";
    public async Task EditOfferAsync(ProductListRow? row)
    {
        if (row == null) return;
        try
        {
            var offer = await _productService.OfferAsync(row.Id);
            if (new OfferWindow(_productService,offer,row.Name) { Owner=System.Windows.Application.Current.MainWindow }.ShowDialog()==true)
                await LoadAsync();
        }
        catch { System.Windows.MessageBox.Show(Loc.Instance.IsArabic ? "تعذر فتح الصنف" : "Unable to open product"); }
    }

    public ICommand RefreshCommand { get; }
    public ICommand OpenNewFormCommand { get; }
    public ICommand CancelNewFormCommand { get; }
    public ICommand SaveNewProductCommand { get; }
    public ICommand GenerateSkuCommand { get; }

    private async Task OpenNewFormAsync()
    {
        NewName = string.Empty;
        NewBarcode = string.Empty;
        NewRetailPrice = 0;
        NewPurchasePrice = 0;
        StatusMessage = string.Empty;
        SelectedCategory ??= Categories.FirstOrDefault();
        SelectedUnit ??= Units.FirstOrDefault();

        NewSku = await _codeGen.NextProductSkuAsync();
        IsNewFormOpen = true;
    }

    private async Task GenerateSkuAsync()
    {
        NewSku = await _codeGen.NextProductSkuAsync();
    }

    public async Task LoadAsync()
    {
        var version = ++_loadVersion;
        var isAr = Loc.Instance.IsArabic;

        var catsRes = await _productService.GetCategoriesCachedAsync(isAr);
        if (version != _loadVersion) return;
        if (catsRes.IsSuccess)
        {
            Categories.Clear();
            foreach (var c in catsRes.Value) Categories.Add(new LookupOption(c.Id, c.Name));
            SelectedCategory ??= Categories.FirstOrDefault();
        }

        var unitsRes = await _productService.GetUnitsCachedAsync(isAr);
        if (version != _loadVersion) return;
        if (unitsRes.IsSuccess)
        {
            Units.Clear();
            foreach (var u in unitsRes.Value) Units.Add(new LookupOption(u.Id, u.Name));
            SelectedUnit ??= Units.FirstOrDefault();
        }

        var prodRes = await _productService.GetProductsAsync(SearchQuery, take: null, isArabic: isAr);
        if (version != _loadVersion) return;
        if (!prodRes.IsSuccess)
        {
            StatusMessage = prodRes.Error ?? "Failed to load products.";
            return;
        }

        Products.Clear();
        foreach (var p in prodRes.Value)
        {
            Products.Add(new ProductListRow(
                p.Id,
                p.SKU,
                isAr ? (p.NameAr ?? p.Name) : p.Name,
                p.CategoryName,
                p.BaseUnitName,
                p.DefaultPurchasePrice,
                p.DefaultRetailPrice,
                p.StockOnHand,
                p.IsActive ? (isAr ? "نشط" : "Active") : (isAr ? "موقوف" : "Inactive")));
        }
    }

    private async Task SaveNewProductAsync()
    {
        if (SelectedCategory is null || SelectedUnit is null) return;
        try
        {
            _auth.EnsureRole(AppRole.Supervisor, "CreateProduct");

            var res = await _productService.CreateProductAsync(new CreateProductRequest(
                NewSku,
                NewName,
                SelectedCategory.Id,
                SelectedUnit.Id,
                NewBarcode,
                NewPurchasePrice,
                NewRetailPrice));

            if (res.IsFailure)
            {
                StatusMessage = res.Error ?? "Failed to create product.";
                return;
            }

            var savedName = NewName;
            NewSku = string.Empty;
            NewName = string.Empty;
            NewBarcode = string.Empty;
            NewRetailPrice = 0m;
            NewPurchasePrice = 0m;
            IsNewFormOpen = false;
            StatusMessage = Loc.Instance.IsArabic
                ? $"✔ تم حفظ الصنف '{savedName}'"
                : $"✔ Product '{savedName}' saved.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }
}

public sealed record ProductListRow(long Id, string SKU, string Name, string Category, string BaseUnit, decimal PurchasePrice, decimal RetailPrice, decimal StockOnHand, string Status);
public sealed record LookupOption(long Id, string Name);
