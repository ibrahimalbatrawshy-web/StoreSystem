using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.Services;
using StoreManagement.Domain.Catalog;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Desktop.ViewModels;

public sealed class ProductsViewModel : ViewModelBase
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly CodeGeneratorService _codeGen;
    private string _searchQuery = string.Empty;
    private bool _isNewFormOpen;
    private string _newSku = string.Empty;
    private string _newName = string.Empty;
    private string _newBarcode = string.Empty;
    private decimal _newRetailPrice;
    private decimal _newPurchasePrice;
    private LookupOption? _selectedCategory;
    private LookupOption? _selectedUnit;
    private string _statusMessage = string.Empty;

    public ProductsViewModel(IDbContextFactory<StoreDbContext> dbFactory, CodeGeneratorService codeGen)
    {
        _dbFactory = dbFactory;
        _codeGen   = codeGen;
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

    public ICommand RefreshCommand { get; }
    public ICommand OpenNewFormCommand { get; }
    public ICommand CancelNewFormCommand { get; }
    public ICommand SaveNewProductCommand { get; }
    public ICommand GenerateSkuCommand { get; }

    private async Task OpenNewFormAsync()
    {
        NewName         = string.Empty;
        NewBarcode      = string.Empty;
        NewRetailPrice  = 0;
        NewPurchasePrice = 0;
        StatusMessage   = string.Empty;
        SelectedCategory ??= Categories.FirstOrDefault();
        SelectedUnit     ??= Units.FirstOrDefault();

        NewSku = await _codeGen.NextProductSkuAsync();
        IsNewFormOpen = true;
    }

    private async Task GenerateSkuAsync()
    {
        NewSku = await _codeGen.NextProductSkuAsync();
    }

    public async Task LoadAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var isAr = Loc.Instance.IsArabic;
        Categories.Clear();
        var cats = await db.Categories.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
            .Select(x => new LookupOption(x.Id, isAr ? (x.NameAr ?? x.Name) : x.Name)).ToListAsync();
        foreach (var c in cats) Categories.Add(c);
        SelectedCategory ??= Categories.FirstOrDefault();

        Units.Clear();
        var units = await db.Units.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
            .Select(x => new LookupOption(x.Id, isAr ? (x.NameAr ?? x.Name) : x.Name)).ToListAsync();
        foreach (var u in units) Units.Add(u);
        SelectedUnit ??= Units.FirstOrDefault();

        var query = db.Products
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.BaseUnit)
            .Include(x => x.ProductUnits)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            var term = SearchQuery.Trim();
            query = query.Where(x => x.SKU.Contains(term) || x.Name.Contains(term));
        }

        var rows = await query
            .OrderBy(x => x.Name)
            .Take(100)
            .ToListAsync();

        var stockByProduct = await db.StockBalances
            .AsNoTracking()
            .GroupBy(x => x.ProductId)
            .Select(g => new { ProductId = g.Key, Total = g.Sum(x => x.QuantityBase) })
            .ToDictionaryAsync(x => x.ProductId, x => x.Total);

        Products.Clear();
        foreach (var p in rows)
        {
            var basePu = p.ProductUnits.FirstOrDefault(x => x.IsBaseUnit) ?? p.ProductUnits.FirstOrDefault();
            stockByProduct.TryGetValue(p.Id, out var onHand);
            Products.Add(new ProductListRow(
                p.Id,
                p.SKU,
                p.Name,
                p.Category.Name,
                p.BaseUnit.Name,
                basePu?.DefaultPurchasePrice ?? 0m,
                basePu?.DefaultRetailPrice ?? 0m,
                onHand,
                p.IsActive ? "Active" : "Inactive"));
        }
    }

    private async Task SaveNewProductAsync()
    {
        if (SelectedCategory is null || SelectedUnit is null) return;
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var category = await db.Categories.SingleAsync(x => x.Id == SelectedCategory.Id);
            var unit = await db.Units.SingleAsync(x => x.Id == SelectedUnit.Id);

            var product = new Product(NewSku, NewName, category, unit);
            var baseUnit = product.ProductUnits.Single();
            baseUnit.SetDefaultPrices(NewPurchasePrice > 0 ? NewPurchasePrice : null, NewRetailPrice > 0 ? NewRetailPrice : null);

            if (!string.IsNullOrWhiteSpace(NewBarcode))
            {
                product.AddBarcode(baseUnit, NewBarcode.Trim(), BarcodeType.Ean13, isPrimary: true);
            }

            db.Products.Add(product);
            await db.SaveChangesAsync();

            NewSku = string.Empty;
            NewName = string.Empty;
            NewBarcode = string.Empty;
            NewRetailPrice = 0m;
            NewPurchasePrice = 0m;
            IsNewFormOpen = false;
            StatusMessage = $"Product '{product.Name}' saved.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }
}

public sealed record ProductListRow(
    long Id,
    string SKU,
    string Name,
    string Category,
    string BaseUnit,
    decimal PurchasePrice,
    decimal RetailPrice,
    decimal StockOnHand,
    string Status);

public sealed record LookupOption(long Id, string Name);
