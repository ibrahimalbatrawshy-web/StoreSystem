using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.Services;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Sales;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Desktop.ViewModels;

public sealed class PosViewModel : ViewModelBase
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly CodeGeneratorService _codeGen;
    private readonly List<CustomerOption> _allCustomers = [];
    private string _searchText = string.Empty;
    private string _customerSearchText = string.Empty;
    private CustomerOption? _selectedCustomer;
    private PaymentMethodOption? _selectedPaymentMethod;
    private decimal _tenderAmount;
    private string _statusMessage = "جاهز لمسح الباركود أو البحث عن صنف.";
    private bool _hasError;
    private PosCartLine? _selectedCartLine;
    private bool _isHeldSalesOpen;
    private HeldSaleRow? _selectedHeldSale;

    public PosViewModel(IDbContextFactory<StoreDbContext> dbFactory, CodeGeneratorService codeGen)
    {
        _dbFactory = dbFactory;
        _codeGen   = codeGen;
        AddProductCommand = new AsyncRelayCommand(SearchAndAddAsync);
        SelectCustomerCommand = new RelayCommand(SelectFirstMatchingCustomer);
        IncrementQtyCommand = new RelayCommand(() => AdjustSelectedQty(1m), () => SelectedCartLine is not null);
        DecrementQtyCommand = new RelayCommand(() => AdjustSelectedQty(-1m), () => SelectedCartLine is not null);
        RemoveLineCommand = new RelayCommand(RemoveSelectedLine, () => SelectedCartLine is not null);
        ClearCartCommand = new RelayCommand(ClearCart, () => CartLines.Count > 0);
        PostSaleCommand = new AsyncRelayCommand(PostSaleAsync, () => CartLines.Count > 0);
        HoldSaleCommand = new AsyncRelayCommand(HoldSaleAsync, () => CartLines.Count > 0);
        ToggleHeldSalesCommand = new AsyncRelayCommand(ToggleHeldSalesAsync);
        ResumeHeldSaleCommand = new AsyncRelayCommand(() => ResumeHeldSaleAsync(SelectedHeldSale), () => SelectedHeldSale is not null);
    }

    public string SearchText { get => _searchText; set => SetProperty(ref _searchText, value); }

    public string CustomerSearchText
    {
        get => _customerSearchText;
        set
        {
            if (SetProperty(ref _customerSearchText, value))
                ApplyCustomerFilter(autoSelectExactMatch: true);
        }
    }

    public CustomerOption? SelectedCustomer
    {
        get => _selectedCustomer;
        set
        {
            if (SetProperty(ref _selectedCustomer, value))
            {
                OnPropertyChanged(nameof(HasRegisteredCustomerSelected));
                OnPropertyChanged(nameof(SelectedCustomerBalanceText));
            }
        }
    }

    public PaymentMethodOption? SelectedPaymentMethod
    {
        get => _selectedPaymentMethod;
        set
        {
            if (SetProperty(ref _selectedPaymentMethod, value))
            {
                OnPropertyChanged(nameof(IsCreditPayment));
                OnPaymentMethodChanged();
            }
        }
    }

    public bool IsCreditPayment => SelectedPaymentMethod?.MethodType == PaymentMethodType.CustomerCredit;
    public bool HasRegisteredCustomerSelected => SelectedCustomer is { IsWalkIn: false };
    public string SelectedCustomerBalanceText => SelectedCustomer is { IsWalkIn: false } c
        ? $"{Loc.Instance["CurrentBalanceLabel"]} {c.Balance:N2}  |  {Loc.Instance["CreditLimitLabel"]} {c.CreditLimit:N2}"
        : string.Empty;
    public decimal TenderAmount
    {
        get => _tenderAmount;
        set
        {
            if (SetProperty(ref _tenderAmount, value))
                OnPropertyChanged(nameof(ChangeAmount));
        }
    }
    public string StatusMessage { get => _statusMessage; set => SetProperty(ref _statusMessage, value); }
    public bool HasError { get => _hasError; set => SetProperty(ref _hasError, value); }
    public PosCartLine? SelectedCartLine { get => _selectedCartLine; set => SetProperty(ref _selectedCartLine, value); }
    public bool IsHeldSalesOpen { get => _isHeldSalesOpen; set => SetProperty(ref _isHeldSalesOpen, value); }
    public HeldSaleRow? SelectedHeldSale { get => _selectedHeldSale; set => SetProperty(ref _selectedHeldSale, value); }

    public decimal Subtotal => CartLines.Sum(x => x.LineTotal);
    public decimal GrandTotal => Subtotal;
    public decimal ChangeAmount => Math.Max(0m, TenderAmount - GrandTotal);

    public ObservableCollection<PosCartLine> CartLines { get; } = [];
    public ObservableCollection<PosCatalogItem> QuickCatalog { get; } = [];
    public ObservableCollection<CustomerOption> Customers { get; } = [];
    public ObservableCollection<PaymentMethodOption> PaymentMethods { get; } = [];
    public ObservableCollection<HeldSaleRow> HeldSales { get; } = [];

    public ICommand AddProductCommand { get; }
    public ICommand SelectCustomerCommand { get; }
    public ICommand IncrementQtyCommand { get; }
    public ICommand DecrementQtyCommand { get; }
    public ICommand RemoveLineCommand { get; }
    public ICommand ClearCartCommand { get; }
    public ICommand PostSaleCommand { get; }
    public ICommand HoldSaleCommand { get; }
    public ICommand ToggleHeldSalesCommand { get; }
    public ICommand ResumeHeldSaleCommand { get; }

    public async Task LoadAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var isAr = Loc.Instance.IsArabic;

        var ledgerBalances = await db.CustomerTransactions
            .AsNoTracking()
            .GroupBy(x => x.CustomerId)
            .Select(g => new { CustomerId = g.Key, Balance = g.Sum(x => x.Debit - x.Credit) })
            .ToDictionaryAsync(x => x.CustomerId, x => x.Balance);

        var customerRows = await db.Customers
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderByDescending(x => x.IsWalkIn)
            .ThenBy(x => x.Name)
            .ToListAsync();

        _allCustomers.Clear();
        foreach (var x in customerRows)
        {
            ledgerBalances.TryGetValue(x.Id, out var ledgerBal);
            var displayName = isAr ? (x.NameAr ?? x.Name) : x.Name;
            _allCustomers.Add(new CustomerOption(
                x.Id,
                x.CustomerCode,
                displayName,
                x.Phone,
                x.CreditLimit,
                x.OpeningBalance + ledgerBal,
                x.IsWalkIn));
        }

        ApplyCustomerFilter(autoSelectExactMatch: false);
        SelectedCustomer ??= Customers.FirstOrDefault();

        var methods = await db.PaymentMethods
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Id)
            .Select(x => new PaymentMethodOption(x.Id, x.Code, isAr ? (x.NameAr ?? x.Name) : x.Name, x.MethodType))
            .ToListAsync();

        PaymentMethods.Clear();
        foreach (var m in methods) PaymentMethods.Add(m);
        SelectedPaymentMethod = PaymentMethods.FirstOrDefault();

        await LoadQuickCatalogAsync(db);
    }

    private void OnPaymentMethodChanged()
    {
        if (IsCreditPayment)
        {
            TenderAmount = 0m;
            if (SelectedCustomer is { IsWalkIn: true })
                SelectedCustomer = null;
        }
        else
        {
            TenderAmount = GrandTotal;
            if (SelectedCustomer is null)
                SelectedCustomer = _allCustomers.FirstOrDefault(x => x.IsWalkIn) ?? _allCustomers.FirstOrDefault();
        }

        ApplyCustomerFilter(autoSelectExactMatch: false);
    }

    private void ApplyCustomerFilter(bool autoSelectExactMatch)
    {
        var query = CustomerSearchText.Trim();
        var previousSelection = SelectedCustomer;

        var filtered = _allCustomers.Where(c =>
        {
            if (IsCreditPayment && c.IsWalkIn)
                return false;

            if (string.IsNullOrEmpty(query))
                return true;

            return c.Code.Contains(query, StringComparison.OrdinalIgnoreCase)
                || c.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(c.Phone) && c.Phone.Contains(query, StringComparison.OrdinalIgnoreCase));
        }).ToList();

        Customers.Clear();
        foreach (var c in filtered)
            Customers.Add(c);

        if (autoSelectExactMatch && !string.IsNullOrEmpty(query))
        {
            var exact = filtered.FirstOrDefault(c => c.Code.Equals(query, StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
            {
                SelectedCustomer = exact;
                return;
            }

            if (filtered.Count == 1)
            {
                SelectedCustomer = filtered[0];
                return;
            }
        }

        if (previousSelection is not null && filtered.Any(c => c.Id == previousSelection.Id))
        {
            SelectedCustomer = filtered.First(c => c.Id == previousSelection.Id);
        }
        else if (!IsCreditPayment && string.IsNullOrEmpty(query))
        {
            SelectedCustomer = filtered.FirstOrDefault(c => c.IsWalkIn) ?? filtered.FirstOrDefault();
        }
    }

    private void SelectFirstMatchingCustomer()
    {
        if (Customers.Count > 0)
        {
            SelectedCustomer = Customers[0];
            HasError = false;
        }
    }

    private async Task LoadQuickCatalogAsync(StoreDbContext db)
    {
        var items = await (
            from pu in db.ProductUnits.AsNoTracking().Include(x => x.Product).Include(x => x.Unit)
            where pu.IsActive && pu.IsSaleUnit && pu.Product.IsActive
            orderby pu.Product.Name
            select new
            {
                pu.ProductId,
                ProductUnitId = pu.Id,
                pu.Product.SKU,
                pu.Product.Name,
                UnitName = pu.Unit.Name,
                Price = pu.DefaultRetailPrice ?? 0m
            }).Take(30).ToListAsync();

        QuickCatalog.Clear();
        foreach (var item in items)
        {
            QuickCatalog.Add(new PosCatalogItem(item.ProductId, item.ProductUnitId, item.SKU, item.Name, item.UnitName, item.Price));
        }
    }

    public async Task SearchAndAddAsync()
    {
        var query = SearchText.Trim();
        if (string.IsNullOrWhiteSpace(query)) return;

        await using var db = await _dbFactory.CreateDbContextAsync();

        // 1. Try exact barcode match
        var barcodeMatch = await db.ProductBarcodes
            .AsNoTracking()
            .Include(x => x.ProductUnit)
                .ThenInclude(pu => pu.Product)
            .Include(x => x.ProductUnit)
                .ThenInclude(pu => pu.Unit)
            .FirstOrDefaultAsync(x => x.IsActive && x.Barcode == query);

        if (barcodeMatch is not null)
        {
            AddProductUnitToCart(barcodeMatch.ProductUnit);
            SearchText = string.Empty;
            return;
        }

        // 2. Try SKU or Name match
        var unitMatch = await db.ProductUnits
            .AsNoTracking()
            .Include(x => x.Product)
            .Include(x => x.Unit)
            .Where(x => x.IsActive && x.IsSaleUnit && x.Product.IsActive &&
                        (x.Product.SKU == query || x.Product.Name.Contains(query)))
            .OrderByDescending(x => x.Product.SKU == query)
            .FirstOrDefaultAsync();

        if (unitMatch is not null)
        {
            AddProductUnitToCart(unitMatch);
            SearchText = string.Empty;
            return;
        }

        HasError = true;
        StatusMessage = $"No active product found for '{query}'.";
    }

    public void AddCatalogItem(PosCatalogItem item)
    {
        var existing = CartLines.FirstOrDefault(x => x.ProductUnitId == item.ProductUnitId);
        if (existing is not null)
        {
            existing.Quantity += 1m;
        }
        else
        {
            var line = new PosCartLine(item.ProductId, item.ProductUnitId, item.SKU, item.Name, item.UnitName, 1m, item.UnitPrice);
            line.PropertyChanged += (_, _) => RecalculateTotals();
            CartLines.Add(line);
        }

        RecalculateTotals();
        HasError = false;
        StatusMessage = $"Added {item.Name} ({item.UnitName}).";
    }

    private void AddProductUnitToCart(Domain.Catalog.ProductUnit pu)
    {
        AddCatalogItem(new PosCatalogItem(
            pu.ProductId,
            pu.Id,
            pu.Product.SKU,
            pu.Product.Name,
            pu.Unit.Name,
            pu.DefaultRetailPrice ?? 0m));
    }

    private void AdjustSelectedQty(decimal delta)
    {
        if (SelectedCartLine is null) return;
        var next = SelectedCartLine.Quantity + delta;
        if (next <= 0)
        {
            CartLines.Remove(SelectedCartLine);
        }
        else
        {
            SelectedCartLine.Quantity = next;
        }
        RecalculateTotals();
    }

    private void RemoveSelectedLine()
    {
        if (SelectedCartLine is null) return;
        CartLines.Remove(SelectedCartLine);
        RecalculateTotals();
    }

    private void ClearCart()
    {
        CartLines.Clear();
        TenderAmount = 0m;
        CustomerSearchText = string.Empty;
        RecalculateTotals();
        HasError = false;
        StatusMessage = "Cart cleared.";
    }

    private void RecalculateTotals()
    {
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(GrandTotal));
        TenderAmount = IsCreditPayment ? 0m : GrandTotal;
        OnPropertyChanged(nameof(ChangeAmount));
        CommandManager.InvalidateRequerySuggested();
    }

    private async Task PostSaleAsync()
    {
        if (CartLines.Count == 0 || SelectedPaymentMethod is null) return;

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            var warehouse = await db.Warehouses.FirstAsync(x => x.IsDefault && x.IsActive);
            var priceType = await db.PriceTypes.FirstAsync(x => x.IsDefault && x.IsActive);
            var paymentMethod = await db.PaymentMethods.FirstAsync(x => x.Id == SelectedPaymentMethod.Id);
            var openSession = await db.CashSessions.FirstOrDefaultAsync(x => x.Status == CashSessionStatus.Open);

            long? customerId = SelectedCustomer is { IsWalkIn: false } ? SelectedCustomer.Id : null;

            if (paymentMethod.MethodType == PaymentMethodType.CustomerCredit && !customerId.HasValue)
            {
                HasError = true;
                StatusMessage = Loc.Instance.IsArabic
                    ? "لازم تختار عميل مسجل (غير العميل النقدي) عشان ترحّل الفاتورة آجل."
                    : "Please select a registered customer (not Walk-in) for a credit sale.";
                return;
            }

            await using var tx = await db.Database.BeginTransactionAsync();

            var invoiceNumber = await _codeGen.NextSalesInvoiceNumberAsync();

            var invoice = new SalesInvoice(
                invoiceNumber,
                warehouse.Id,
                priceType,
                DateTime.UtcNow,
                customerId,
                openSession?.Id);

            var lineBalances = new List<(SalesInvoiceLine Line, StockBalance Balance, Domain.Catalog.Product Product)>();

            foreach (var cartLine in CartLines)
            {
                var product = await db.Products.SingleAsync(x => x.Id == cartLine.ProductId);
                var productUnit = await db.ProductUnits
                    .Include(x => x.Product)
                    .Include(x => x.Unit)
                    .SingleAsync(x => x.Id == cartLine.ProductUnitId);

                var balance = await db.StockBalances.SingleOrDefaultAsync(
                    x => x.WarehouseId == warehouse.Id && x.ProductId == product.Id);

                if (balance is null)
                {
                    if (!product.AllowNegativeStock)
                        throw new InvalidOperationException($"No stock balance for '{product.Name}'. Receive purchase stock first.");

                    balance = new StockBalance(warehouse.Id, product.Id);
                    db.StockBalances.Add(balance);
                }

                var requiredBase = productUnit.ToBaseQuantity(cartLine.Quantity);
                if (balance.AvailableBase < requiredBase && !product.AllowNegativeStock)
                    throw new InvalidOperationException($"Insufficient stock for '{product.Name}' (Available: {balance.AvailableBase:N2}).");

                var invLine = invoice.AddLine(product, productUnit, cartLine.Quantity, cartLine.UnitPrice, costAtSale: balance.AverageCostBase);
                lineBalances.Add((invLine, balance, product));
            }

            invoice.Post();

            var payAmount = paymentMethod.MethodType == PaymentMethodType.CustomerCredit
                ? 0m
                : Math.Min(TenderAmount, invoice.GrandTotal);

            if (payAmount > 0)
            {
                invoice.AddPayment(TenderAmount);
            }

            db.SalesInvoices.Add(invoice);
            await db.SaveChangesAsync();

            foreach (var (invLine, balance, product) in lineBalances)
            {
                var before = balance.QuantityBase;
                balance.ApplyMovement(-invLine.QuantityBase, balance.AverageCostBase, product.AllowNegativeStock, invoice.InvoiceDateUtc);
                db.StockMovements.Add(new StockMovement(
                    warehouse.Id,
                    product.Id,
                    StockMovementType.Sale,
                    -invLine.QuantityBase,
                    before,
                    balance.QuantityBase,
                    invLine.CostAtSale,
                    invoice.Id,
                    invLine.Id));
            }

            if (payAmount > 0)
            {
                db.SalesPayments.Add(new SalesPayment(
                    invoice,
                    paymentMethod,
                    TenderAmount,
                    invoice.InvoiceDateUtc,
                    openSession?.Id,
                    paymentMethod.RequiresReference ? $"REF-{invoice.InvoiceNumber}" : null));

                if (openSession is not null && paymentMethod.AffectsCashDrawer)
                {
                    db.CashTransactions.Add(new CashTransaction(
                        openSession.Id,
                        CashTransactionType.Sale,
                        CashDirection.In,
                        payAmount,
                        invoice.InvoiceDateUtc,
                        2,
                        invoice.Id,
                        $"POS Sale {invoice.InvoiceNumber}"));
                }
            }

            if (customerId.HasValue)
            {
                db.CustomerTransactions.Add(new CustomerTransaction(
                    customerId.Value,
                    CustomerTransactionType.Sale,
                    2,
                    invoice.Id,
                    invoice.GrandTotal,
                    0m,
                    invoice.GrandTotal,
                    invoice.InvoiceDateUtc));

                if (payAmount > 0)
                {
                    db.CustomerTransactions.Add(new CustomerTransaction(
                        customerId.Value,
                        CustomerTransactionType.Payment,
                        2,
                        invoice.Id,
                        0m,
                        payAmount,
                        invoice.GrandTotal - payAmount,
                        invoice.InvoiceDateUtc));
                }
            }

            await db.SaveChangesAsync();
            await tx.CommitAsync();

            var postedNumber = invoice.InvoiceNumber;
            var total = invoice.GrandTotal;
            ClearCart();
            HasError = false;
            StatusMessage = $"Posted {postedNumber} • Total {total:N2} successfully.";
        }
        catch (Exception ex)
        {
            HasError = true;
            StatusMessage = ex.Message;
        }
    }

    private async Task HoldSaleAsync()
    {
        if (CartLines.Count == 0) return;
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var warehouse = await db.Warehouses.FirstAsync(x => x.IsDefault && x.IsActive);
            var openSession = await db.CashSessions.FirstOrDefaultAsync(x => x.Status == CashSessionStatus.Open);
            var payload = System.Text.Json.JsonSerializer.Serialize(CartLines.Select(x => new HeldCartPayloadItem(
                x.ProductId, x.ProductUnitId, x.SKU, x.ProductName, x.UnitName, x.Quantity, x.UnitPrice)));
            var held = new HeldSale($"HOLD-{DateTime.UtcNow:yyyyMMddHHmmss}", payload, SelectedCustomer?.Id, openSession?.Id, warehouse.Id);
            db.HeldSales.Add(held);
            await db.SaveChangesAsync();

            ClearCart();
            HasError = false;
            StatusMessage = Loc.Instance.IsArabic
                ? $"✔ تم تعليق الفاتورة برقم {held.HoldNumber}"
                : $"Sale held as {held.HoldNumber}.";
            await LoadHeldSalesAsync();
        }
        catch (Exception ex)
        {
            HasError = true;
            StatusMessage = ex.Message;
        }
    }

    private async Task ToggleHeldSalesAsync()
    {
        IsHeldSalesOpen = !IsHeldSalesOpen;
        if (IsHeldSalesOpen)
            await LoadHeldSalesAsync();
    }

    private async Task LoadHeldSalesAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var held = await db.HeldSales
            .AsNoTracking()
            .Where(h => !h.IsResumed)
            .OrderByDescending(h => h.HeldAtUtc)
            .Take(20)
            .ToListAsync();

        HeldSales.Clear();
        foreach (var h in held)
        {
            var items = System.Text.Json.JsonSerializer.Deserialize<List<HeldCartPayloadItem>>(h.PayloadJson) ?? [];
            var total = items.Sum(i => decimal.Round(i.Quantity * i.UnitPrice, 2));
            HeldSales.Add(new HeldSaleRow(
                h.Id,
                h.HoldNumber,
                h.HeldAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                items.Count,
                total));
        }
    }

    private async Task ResumeHeldSaleAsync(HeldSaleRow? row)
    {
        if (row is null) return;
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var held = await db.HeldSales.SingleOrDefaultAsync(h => h.Id == row.Id && !h.IsResumed);
            if (held is null) return;

            var items = System.Text.Json.JsonSerializer.Deserialize<List<HeldCartPayloadItem>>(held.PayloadJson) ?? [];
            ClearCart();

            foreach (var item in items)
            {
                var productId = item.ProductId;
                var productUnitId = item.ProductUnitId;
                var unitName = item.UnitName;

                if (productUnitId <= 0 && !string.IsNullOrWhiteSpace(item.SKU))
                {
                    var pu = await db.ProductUnits.AsNoTracking()
                        .Include(x => x.Product)
                        .Include(x => x.Unit)
                        .FirstOrDefaultAsync(x => x.Product.SKU == item.SKU && x.IsBaseUnit);
                    if (pu is not null)
                    {
                        productId = pu.ProductId;
                        productUnitId = pu.Id;
                        unitName = pu.Unit.Name;
                    }
                }

                if (productId > 0 && productUnitId > 0)
                {
                    CartLines.Add(new PosCartLine(
                        productId,
                        productUnitId,
                        item.SKU,
                        item.ProductName,
                        unitName ?? "Piece",
                        item.Quantity,
                        item.UnitPrice));
                }
            }

            if (held.CustomerId.HasValue)
            {
                var match = _allCustomers.FirstOrDefault(c => c.Id == held.CustomerId.Value);
                if (match is not null)
                    SelectedCustomer = match;
            }

            held.Resume();
            await db.SaveChangesAsync();

            IsHeldSalesOpen = false;
            RecalculateTotals();
            HasError = false;
            StatusMessage = Loc.Instance.IsArabic
                ? $"✔ تم استرجاع الفاتورة المعلّقة {held.HoldNumber}"
                : $"Resumed held sale {held.HoldNumber}.";
            await LoadHeldSalesAsync();
        }
        catch (Exception ex)
        {
            HasError = true;
            StatusMessage = ex.Message;
        }
    }
}

public sealed record HeldSaleRow(long Id, string HoldNumber, string HeldAt, int ItemCount, decimal Total);
public sealed record HeldCartPayloadItem(long ProductId, long ProductUnitId, string SKU, string ProductName, string? UnitName, decimal Quantity, decimal UnitPrice);

public sealed class PosCartLine : ViewModelBase
{
    private decimal _quantity;
    private decimal _unitPrice;

    public PosCartLine(long productId, long productUnitId, string sku, string productName, string unitName, decimal quantity, decimal unitPrice)
    {
        ProductId = productId;
        ProductUnitId = productUnitId;
        SKU = sku;
        ProductName = productName;
        UnitName = unitName;
        _quantity = quantity;
        _unitPrice = unitPrice;
    }

    public long ProductId { get; }
    public long ProductUnitId { get; }
    public string SKU { get; }
    public string ProductName { get; }
    public string UnitName { get; }
    public decimal Quantity
    {
        get => _quantity;
        set
        {
            if (SetProperty(ref _quantity, value))
                OnPropertyChanged(nameof(LineTotal));
        }
    }
    public decimal UnitPrice
    {
        get => _unitPrice;
        set
        {
            if (SetProperty(ref _unitPrice, value))
                OnPropertyChanged(nameof(LineTotal));
        }
    }
    public decimal LineTotal => decimal.Round(Quantity * UnitPrice, 2);
}

public sealed record PosCatalogItem(long ProductId, long ProductUnitId, string SKU, string Name, string UnitName, decimal UnitPrice);
public sealed record CustomerOption(
    long Id,
    string Code,
    string Name,
    string? Phone,
    decimal CreditLimit,
    decimal Balance,
    bool IsWalkIn)
{
    public string DisplayName => IsWalkIn ? Name : $"{Code} - {Name}";
}
public sealed record PaymentMethodOption(long Id, string Code, string Name, PaymentMethodType MethodType);
