using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.Services;
using StoreManagement.Domain.Sales;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop.ViewModels;

public sealed class PosViewModel : ViewModelBase
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly ICartService _cartService;
    private readonly ISalesService _salesService;
    private readonly IProductService _productService;
    private readonly ICustomerService _customerService;
    private readonly ReceiptPrintService _printer;

    private readonly List<CustomerOption> _allCustomers = [];
    private string _searchText = string.Empty;
    private string _customerSearchText = string.Empty;
    private CustomerOption? _selectedCustomer;
    private PaymentMethodOption? _selectedPaymentMethod;
    private decimal _tenderAmount;
    private string _statusMessage = Loc.Instance["PosSearchHint"];
    private bool _hasError;
    private PosCartLine? _selectedCartLine;
    private bool _isHeldSalesOpen;
    private HeldSaleRow? _selectedHeldSale;
    private PostedSaleDto? _lastPostedSale;

    private readonly IAuthorizationService _auth;
    private bool _shiftClosed;
    public bool IsManager => _auth.IsInRole(AppRole.Manager);
    public bool NeedsShift => _shiftClosed && (IsCreditPayment ? TenderAmount > 0m : SelectedPaymentMethod?.AffectsCashDrawer == true);
    private string _depositText = "";
    public string DepositText
    {
        get => _depositText;
        set
        {
            if (SetProperty(ref _depositText, value) && IsCreditPayment)
                TenderAmount = string.IsNullOrWhiteSpace(value) ? 0m :
                    decimal.TryParse(value, System.Globalization.NumberStyles.AllowDecimalPoint,
                        System.Globalization.CultureInfo.CurrentCulture, out var amount) ? amount : -1m;
        }
    }
    public ICommand OpenShiftCommand { get; }

    private void SetShiftClosed(bool closed)
    {
        _shiftClosed = closed;
        OnPropertyChanged(nameof(NeedsShift));
    }

    public PosViewModel(
        IDbContextFactory<StoreDbContext> dbFactory,
        ICartService cartService,
        ISalesService salesService,
        IProductService productService,
        ICustomerService customerService,
        ReceiptPrintService printer, IAuthorizationService auth)
    {
        _dbFactory = dbFactory;
        _cartService = cartService;
        _salesService = salesService;
        _productService = productService;
        _customerService = customerService;
        _printer = printer;
        _auth = auth;
        OpenShiftCommand = new RelayCommand(RequestShift);

        AddProductCommand = new AsyncRelayCommand(SearchAndAddAsync);
        SelectCustomerCommand = new RelayCommand(SelectFirstMatchingCustomer);
        SetQtyCommand = new RelayCommand(SetSelectedQuantity,()=>SelectedCartLine!=null);
        IncrementQtyCommand = new RelayCommand(() => AdjustSelectedQty(1m), () => SelectedCartLine is not null);
        DecrementQtyCommand = new RelayCommand(() => AdjustSelectedQty(-1m), () => SelectedCartLine is not null);
        RemoveLineCommand = new RelayCommand(RemoveSelectedLine, () => SelectedCartLine is not null);
        ClearCartCommand = new RelayCommand(ClearCart, () => CartLines.Count > 0);
        PostSaleCommand = new AsyncRelayCommand(PostSaleAsync, () => CartLines.Count > 0);
        HoldSaleCommand = new AsyncRelayCommand(HoldSaleAsync, () => IsManager && CartLines.Count > 0);
        ToggleHeldSalesCommand = new AsyncRelayCommand(ToggleHeldSalesAsync, () => IsManager);
        ResumeHeldSaleCommand = new AsyncRelayCommand(() => ResumeHeldSaleAsync(SelectedHeldSale), () => IsManager && SelectedHeldSale is not null);
        PrintLastReceiptCommand = new RelayCommand(PrintLastReceipt, () => _lastPostedSale is not null);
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
                if (IsCreditPayment) DepositText = "";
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
                OnPropertyChanged(nameof(IsCashPayment));
                OnPropertyChanged(nameof(NeedsShift));
                OnPaymentMethodChanged();
            }
        }
    }

    public bool IsCreditPayment => SelectedPaymentMethod?.MethodType == PaymentMethodType.CustomerCredit;
    private string _cardText="";
    public string SplitLabel => Loc.Instance.IsArabic ? "جزء بالبطاقة (اختياري)" : "Card portion (optional)";
    public string CardText
    {
        get => _cardText;
        set { if(SetProperty(ref _cardText,value)) OnPropertyChanged(nameof(CashPreview)); }
    }
    private decimal CardPart => string.IsNullOrWhiteSpace(CardText) ? 0 :
        decimal.TryParse(CardText, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.CurrentCulture,out var n) && n>0 ? n : -1;
    public string CashPreview => CardPart==0 ? "" : CardPart>0 && CardPart<GrandTotal && decimal.Round(CardPart,2)==CardPart ?
        (Loc.Instance.IsArabic ? $"المطلوب نقدًا {GrandTotal-CardPart:N2}" : $"Cash due {GrandTotal-CardPart:N2}") :
        (Loc.Instance.IsArabic ? "راجع مبلغ البطاقة" : "Check card amount");
    public bool IsCashPayment => SelectedPaymentMethod?.MethodType == PaymentMethodType.Cash;
    public PostedSaleDto? LastPostedSale => _lastPostedSale;
    public bool HasRegisteredCustomerSelected => SelectedCustomer is { IsWalkIn: false };

    public string SelectedCustomerBalanceText
    {
        get
        {
            if (SelectedCustomer is not { IsWalkIn: false } c) return string.Empty;
            var isAr = Loc.Instance.IsArabic;
            return $"{(isAr ? "الرصيد:" : "Balance:")} {c.Balance:N2}  |  {(isAr ? "حد الائتمان:" : "Limit:")} {c.CreditLimit:N2}";
        }
    }

    public decimal TenderAmount
    {
        get => _tenderAmount;
        set
        {
            if (SetProperty(ref _tenderAmount, value))
            {
                OnPropertyChanged(nameof(ChangeAmount));
                OnPropertyChanged(nameof(NeedsShift));
            }
        }
    }

    public string StatusMessage { get => _statusMessage; set => SetProperty(ref _statusMessage, value); }
    public bool HasError { get => _hasError; set => SetProperty(ref _hasError, value); }
    public PosCartLine? SelectedCartLine { get => _selectedCartLine; set => SetProperty(ref _selectedCartLine, value); }
    public bool IsHeldSalesOpen { get => _isHeldSalesOpen; set => SetProperty(ref _isHeldSalesOpen, value); }
    public HeldSaleRow? SelectedHeldSale { get => _selectedHeldSale; set => SetProperty(ref _selectedHeldSale, value); }

    public decimal Subtotal => _cartService.Subtotal;
    public decimal GrandTotal => _cartService.GrandTotal;
    public decimal ChangeAmount => Math.Max(0m, TenderAmount - GrandTotal);

    public ObservableCollection<PosCartLine> CartLines { get; } = [];
    public ObservableCollection<PosCatalogItem> QuickCatalog { get; } = [];
    public ObservableCollection<CustomerOption> Customers { get; } = [];
    public ObservableCollection<PaymentMethodOption> PaymentMethods { get; } = [];
    public ObservableCollection<HeldSaleRow> HeldSales { get; } = [];

    public ICommand AddProductCommand { get; }
    public ICommand SelectCustomerCommand { get; }
    public ICommand SetQtyCommand {get;}
    private string quantityInput="";
    public string QuantityInput {get=>quantityInput;set=>SetProperty(ref quantityInput,value);}
    public string QuantityLabel=>Loc.Instance.IsArabic?"تحديد الكمية":"Set quantity";
    private void SetSelectedQuantity()
    {
        if(SelectedCartLine is not {} line)return;
        var row=_cartService.Items.First(i=>i.ProductUnitId==line.ProductUnitId);
        if(!decimal.TryParse(QuantityInput,System.Globalization.NumberStyles.AllowDecimalPoint,
            System.Globalization.CultureInfo.CurrentCulture,out var qty) || !Domain.Trading.Valid(qty,row.Scale) ||
            row.Reprice(qty).LineTotal<=0)
        {
            HasError=true;
            StatusMessage=Loc.Instance.IsArabic?"راجع الكمية. القطع بأعداد صحيحة والوزن لحد ٣ منازل عشرية.":"Check the quantity and unit precision.";
            return;
        }
        _cartService.UpdateQuantity(line.ProductUnitId,qty);
        QuantityInput="";
        HasError=false;
        StatusMessage="";
        SyncCartLinesFromService();
    }
    public ICommand IncrementQtyCommand { get; }
    public ICommand DecrementQtyCommand { get; }
    public ICommand RemoveLineCommand { get; }
    public ICommand ClearCartCommand { get; }
    public ICommand PostSaleCommand { get; }
    public ICommand HoldSaleCommand { get; }
    public ICommand ToggleHeldSalesCommand { get; }
    public ICommand ResumeHeldSaleCommand { get; }
    public ICommand PrintLastReceiptCommand { get; }

    public async Task LoadAsync()
    {
        var isAr = Loc.Instance.IsArabic;
        if (!HasError && CartLines.Count == 0) StatusMessage = Loc.Instance["PosSearchHint"];

        var custRes = IsManager ? await _customerService.GetCustomersAsync(isAr) : default;
        if (IsManager && custRes!.IsSuccess)
        {
            _allCustomers.Clear();
            foreach (var c in custRes.Value.Where(x => x.IsActive))
            {
                _allCustomers.Add(new CustomerOption(
                    c.Id, c.Code, c.Name, c.Phone, c.CreditLimit, c.Balance, c.IsWalkIn));
            }
            ApplyCustomerFilter(autoSelectExactMatch: false);
            SelectedCustomer ??= Customers.FirstOrDefault();
        }

        await using var db = await _dbFactory.CreateDbContextAsync();
        var methods = await db.PaymentMethods
            .AsNoTracking()
            .Where(x => x.IsActive && (IsManager || x.MethodType == PaymentMethodType.Cash))
            .OrderBy(x => x.Id)
            .Select(x => new PaymentMethodOption(x.Id, x.Code, isAr ? (x.NameAr ?? x.Name) : x.Name, x.MethodType, x.AffectsCashDrawer))
            .ToListAsync();

        PaymentMethods.Clear();
        foreach (var m in methods) PaymentMethods.Add(m);
        SelectedPaymentMethod = PaymentMethods.FirstOrDefault();
        SetShiftClosed(!await CashDrawer.OpenSessions(db).AnyAsync());

        var prodRes = await _productService.GetProductsAsync(take: 30, isArabic: isAr);
        if (prodRes.IsSuccess)
        {
            QuickCatalog.Clear();
            foreach (var p in prodRes.Value.Where(x => x.IsActive && x.BaseProductUnitId > 0))
            {
                QuickCatalog.Add(new PosCatalogItem(
                    p.Id, p.BaseProductUnitId, p.SKU,
                    isAr ? (p.NameAr ?? p.Name) : p.Name,
                    p.BaseUnitName, p.DefaultRetailPrice,p.Plan,p.Scale));
            }
        }
    }

    private void OnPaymentMethodChanged()
    {
        CardText="";
        DepositText = "";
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
            if (IsCreditPayment && c.IsWalkIn) return false;
            if (string.IsNullOrEmpty(query)) return true;

            return c.Code.Contains(query, StringComparison.OrdinalIgnoreCase)
                || c.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(c.Phone) && c.Phone.Contains(query, StringComparison.OrdinalIgnoreCase));
        }).ToList();

        Customers.Clear();
        foreach (var c in filtered) Customers.Add(c);

        if (autoSelectExactMatch && !string.IsNullOrEmpty(query))
        {
            var exact = filtered.FirstOrDefault(c => c.Code.Equals(query, StringComparison.OrdinalIgnoreCase));
            if (exact is not null) { SelectedCustomer = exact; return; }
            if (filtered.Count == 1) { SelectedCustomer = filtered[0]; return; }
        }

        if (previousSelection is not null && filtered.Any(c => c.Id == previousSelection.Id))
            SelectedCustomer = filtered.First(c => c.Id == previousSelection.Id);
        else if (!IsCreditPayment && string.IsNullOrEmpty(query))
            SelectedCustomer = filtered.FirstOrDefault(c => c.IsWalkIn) ?? filtered.FirstOrDefault();
    }

    private void SelectFirstMatchingCustomer()
    {
        if (Customers.Count > 0)
        {
            SelectedCustomer = Customers[0];
            HasError = false;
        }
    }

    public async Task SearchAndAddAsync()
    {
        var query = SearchText.Trim();
        if (string.IsNullOrWhiteSpace(query)) return;

        var res = await _productService.FindByBarcodeOrSkuAsync(query, Loc.Instance.IsArabic);
        if (res.IsSuccess && res.Value is not null)
        {
            var p = res.Value;
            AddCatalogItem(new PosCatalogItem(
                p.Id, p.BaseProductUnitId, p.SKU,
                Loc.Instance.IsArabic ? (p.NameAr ?? p.Name) : p.Name,
                p.BaseUnitName, p.DefaultRetailPrice,p.Plan,p.Scale));
            SearchText = string.Empty;
            return;
        }

        HasError = true;
        StatusMessage = Loc.Instance.IsArabic ? $"مفيش صنف نشط مطابق لـ «{query}»." : $"No active product found for '{query}'.";
    }

    public void AddCatalogItem(PosCatalogItem item)
    {
        var addRes = _cartService.AddOrIncrement(new CartItemDto(
            item.ProductId, item.ProductUnitId, item.SKU, item.Name, item.UnitName, 1m, item.UnitPrice) { Plan=item.Plan, Retail=item.UnitPrice, Scale=item.Scale });

        if (addRes.IsFailure)
        {
            HasError = true;
            StatusMessage = addRes.Error ?? "Could not add item.";
            return;
        }

        SyncCartLinesFromService();
        HasError = false;
        StatusMessage = Loc.Instance.IsArabic
            ? $"تمت إضافة {item.Name} ({item.UnitName}) للسلة."
            : $"Added {item.Name} ({item.UnitName}).";
    }

    private void SyncCartLinesFromService()
    {
        CartLines.Clear();
        foreach (var item in _cartService.Items)
        {
            var line = new PosCartLine(item.ProductId, item.ProductUnitId, item.SKU, item.ProductName, item.UnitName, item.Quantity, item.UnitPrice);
            line.PropertyChanged += (_, e) =>
            {
                if(e.PropertyName != nameof(line.Quantity)) return;
                line.UnitPrice=item.Reprice(line.Quantity).UnitPrice;
                _cartService.UpdateQuantity(line.ProductUnitId, line.Quantity);
                RecalculateTotals();
            };
            CartLines.Add(line);
        }
        RecalculateTotals();
    }

    private void AdjustSelectedQty(decimal delta)
    {
        if (SelectedCartLine is null) return;
        _cartService.UpdateQuantity(SelectedCartLine.ProductUnitId, SelectedCartLine.Quantity + delta);
        SyncCartLinesFromService();
    }

    private void RemoveSelectedLine()
    {
        if (SelectedCartLine is null) return;
        _cartService.RemoveItem(SelectedCartLine.ProductUnitId);
        SyncCartLinesFromService();
    }

    private void ClearCart()
    {
        _cartService.Clear();
        CartLines.Clear();
        TenderAmount = 0m;
        CustomerSearchText = string.Empty;
        RecalculateTotals();
        HasError = false;
        StatusMessage = Loc.Instance.IsArabic ? "تم تفريغ السلة." : "Cart cleared.";
    }

    private void RecalculateTotals()
    {
        if (_cartService.Items.Count==0) CardText="";
        OnPropertyChanged(nameof(CashPreview));
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(GrandTotal));
        if (!IsCreditPayment) TenderAmount = GrandTotal;
        else if (_cartService.Items.Count == 0) DepositText = "";
        OnPropertyChanged(nameof(ChangeAmount));
        CommandManager.InvalidateRequerySuggested();
    }

    private void RequestShift()
    {
        var dialog = new OpenShiftWindow(_dbFactory, _auth) { Owner = System.Windows.Application.Current.MainWindow };
        if (dialog.ShowDialog() != true) return;
        SetShiftClosed(false);
        HasError = false;
        StatusMessage = Loc.Instance["PosShiftReady"];
    }

    private async Task PostSaleAsync()
    {
        if (_cartService.Items.Count == 0 || SelectedPaymentMethod is null) return;

        long? customerId = SelectedCustomer is { IsWalkIn: false } ? SelectedCustomer.Id : null;
        if (IsCreditPayment && (TenderAmount < 0m || TenderAmount >= GrandTotal || decimal.Round(TenderAmount, 2) != TenderAmount))
        {
            HasError = true;
            StatusMessage = Loc.Instance["InvalidDeposit"];
            return;
        }
        var split = IsManager && IsCashPayment ? CardPart : 0;
        if (split != 0)
        {
            if (split<=0 || split>=GrandTotal || decimal.Round(split,2)!=split || TenderAmount!=GrandTotal)
            {
                HasError=true;
                StatusMessage=Loc.Instance.IsArabic ? "راجع مبلغ البطاقة. المدفوع لازم يساوي إجمالي الفاتورة." : "Check the card portion. Total tender must equal the invoice.";
                return;
            }
            if (System.Windows.MessageBox.Show(Loc.Instance.IsArabic ? $"تم دفع {split:N2} على الجهاز واستلام {GrandTotal-split:N2} نقدًا؟" :
                $"Confirmed {split:N2} on terminal and {GrandTotal-split:N2} cash?",SplitLabel,System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question,System.Windows.MessageBoxResult.No)!=System.Windows.MessageBoxResult.Yes) return;
        }
        var val = _cartService.ValidateForCheckout(
            IsCreditPayment,
            customerId,
            SelectedCustomer?.IsWalkIn ?? true,
            TenderAmount);

        if (val.IsFailure)
        {
            HasError = true;
            StatusMessage = val.Error ?? "Validation failed.";
            return;
        }

        var postRes = await _salesService.PostSaleAsync(new PostSaleRequest(
            _cartService.Items.ToArray(),
            SelectedPaymentMethod.Id,
            TenderAmount,
            customerId,CardPart:split));

        if (postRes.IsFailure)
        {
            HasError = true;
            if (postRes.ErrorCode == "CASH_SESSION_REQUIRED")
            {
                SetShiftClosed(true);
                StatusMessage = Loc.Instance["PosShiftRequired"];
                RequestShift();
                return;
            }
            StatusMessage = postRes.ErrorCode=="INVALID_QUANTITY" && Loc.Instance.IsArabic ? "راجع وزن الصنف أو عدد القطع." : postRes.ErrorCode=="INVALID_PRICE" && Loc.Instance.IsArabic
                ? "السعر اتغير. راجع الأصناف وأضفها للسلة من جديد." : postRes.Error ?? "Failed to post sale.";
            return;
        }

        if (NeedsShift) SetShiftClosed(false);
        _lastPostedSale = postRes.Value;
        OnPropertyChanged(nameof(LastPostedSale));
        ClearCart();
        HasError = false;
        StatusMessage = Loc.Instance.IsArabic
            ? $"✔ تم ترحيل {postRes.Value.InvoiceNumber} • الإجمالي: {postRes.Value.GrandTotal:N2}"
            : $"✔ Posted {postRes.Value.InvoiceNumber} • Total {postRes.Value.GrandTotal:N2}.";
        CommandManager.InvalidateRequerySuggested();
    }

    private void PrintLastReceipt()
    {
        if (_lastPostedSale is null) return;
        _printer.PrintSaleReceipt(_lastPostedSale, showPrintDialog: true);
    }

    private async Task HoldSaleAsync()
    {
        if (_cartService.Items.Count == 0) return;
        var res = await _salesService.HoldSaleAsync(_cartService.Items, SelectedCustomer?.Id);
        if (res.IsFailure)
        {
            HasError = true;
            StatusMessage = res.Error ?? "Failed to hold sale.";
            return;
        }

        ClearCart();
        HasError = false;
        StatusMessage = Loc.Instance.IsArabic
            ? $"✔ تم تعليق الفاتورة برقم {res.Value}"
            : $"Sale held as {res.Value}.";
        await LoadHeldSalesAsync();
    }

    private async Task ToggleHeldSalesAsync()
    {
        IsHeldSalesOpen = !IsHeldSalesOpen;
        if (IsHeldSalesOpen)
            await LoadHeldSalesAsync();
    }

    private async Task LoadHeldSalesAsync()
    {
        var res = await _salesService.GetHeldSalesAsync();
        if (!res.IsSuccess) return;

        HeldSales.Clear();
        foreach (var h in res.Value)
        {
            HeldSales.Add(new HeldSaleRow(
                h.Id,
                h.HoldNumber,
                h.HeldAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                h.ItemCount,
                h.Total));
        }
    }

    private async Task ResumeHeldSaleAsync(HeldSaleRow? row)
    {
        if (row is null) return;
        var res = await _salesService.ResumeHeldSaleAsync(row.Id);
        if (res.IsFailure)
        {
            HasError = true;
            StatusMessage = res.Error ?? "Failed to resume sale.";
            return;
        }

        ClearCart();
        foreach (var item in res.Value.Items)
            _cartService.AddOrIncrement(item);

        if (res.Value.CustomerId.HasValue)
        {
            var match = _allCustomers.FirstOrDefault(c => c.Id == res.Value.CustomerId.Value);
            if (match is not null) SelectedCustomer = match;
        }

        SyncCartLinesFromService();
        IsHeldSalesOpen = false;
        HasError = false;
        StatusMessage = Loc.Instance.IsArabic
            ? $"✔ تم استرجاع الفاتورة المعلّقة {res.Value.HoldNumber}"
            : $"Resumed held sale {res.Value.HoldNumber}.";
        await LoadHeldSalesAsync();
    }
}

public sealed record HeldSaleRow(long Id, string HoldNumber, string HeldAt, int ItemCount, decimal Total);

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

public sealed record PosCatalogItem(long ProductId, long ProductUnitId, string SKU, string Name, string UnitName, decimal UnitPrice, Domain.Catalog.SellingPlan? Plan = null,int Scale=0)
{
    public decimal DisplayPrice => Plan?.Price(UnitPrice,1,Domain.Catalog.SellingPlan.Today) ?? UnitPrice;
}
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
public sealed record PaymentMethodOption(long Id, string Code, string Name, PaymentMethodType MethodType, bool AffectsCashDrawer);
