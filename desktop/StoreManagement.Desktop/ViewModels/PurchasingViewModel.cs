using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.Services;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Services;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Domain.Audit;
using StoreManagement.Domain.Sales;

namespace StoreManagement.Desktop.ViewModels;

public sealed class PurchasingViewModel : ViewModelBase
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly CodeGeneratorService _codeGen;
    private readonly FinancialPostingService _financialPosting;
    private readonly IAuthorizationService _auth;
    private AccountPaymentRequest? _pendingPayment;
    private PendingPurchaseReceipt? _pendingReceipt;
    private bool _isReceiveFormOpen;
    private bool _isNewSupplierFormOpen;
    private bool _isPaySupplierFormOpen;
    private LookupOption? _selectedSupplier;
    private ProductUnitOption? _selectedProductUnit;
    private bool _isPostingReceipt;
    private PurchaseInvoiceRow? _selectedInvoice;
    private PurchaseInvoiceRow? _displayedInvoice;
    private PurchaseDraftLine? _selectedReceiptLine;
    private string _newSupplierCode = string.Empty;
    private string _newSupplierName = string.Empty;
    private string _newSupplierPhone = string.Empty;
    private LookupOption? _selectedPaymentMethodOption;
    private decimal _supplierPaymentAmount;
    private decimal _selectedSupplierBalance;
    private string _statusMessage = string.Empty;

    public PurchasingViewModel(
        IDbContextFactory<StoreDbContext> dbFactory,
        CodeGeneratorService codeGen,
        FinancialPostingService financialPosting, IAuthorizationService auth)
    {
        _dbFactory = dbFactory;
        _financialPosting = financialPosting;
        _auth = auth;
        _codeGen = codeGen;
        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsPostingReceipt);
        OpenReceiveFormCommand = new RelayCommand(OpenReceiveForm, () => !IsPostingReceipt);
        OpenSupplierFormCommand = new AsyncRelayCommand(OpenSupplierFormAsync, () => !IsPostingReceipt);
        OpenPaySupplierFormCommand = new AsyncRelayCommand(OpenPaySupplierFormAsync, () => !IsPostingReceipt);
        GenerateSupplierCodeCommand = new AsyncRelayCommand(GenerateSupplierCodeAsync);
        CancelFormsCommand = new RelayCommand(CancelForms, () => !IsPostingReceipt);
        AddReceiptLineCommand = new RelayCommand(AddReceiptLine, () => IsReceiveFormOpen && !IsPostingReceipt && SelectedProductUnit is not null);
        RemoveReceiptLineCommand = new RelayCommand(RemoveReceiptLine, () => !IsPostingReceipt && SelectedReceiptLine is not null);
        ReceivePurchaseCommand = new AsyncRelayCommand(ReceivePurchaseAsync, () => IsReceiveFormOpen && !IsPostingReceipt
            && SelectedSupplier is not null && ReceiptLines.Count > 0 && !HasInvalidReceipt);
        ViewInvoiceLinesCommand = new AsyncRelayCommand(ViewInvoiceLinesAsync, () => !IsPostingReceipt && SelectedInvoice is not null);
        SaveSupplierCommand = new AsyncRelayCommand(SaveSupplierAsync);
        PaySupplierCommand = new AsyncRelayCommand(PaySupplierAsync);
    }

    public bool IsReceiveFormOpen
    {
        get => _isReceiveFormOpen;
        private set
        {
            if (SetProperty(ref _isReceiveFormOpen, value)) CommandManager.InvalidateRequerySuggested();
        }
    }
    public bool IsPostingReceipt
    {
        get => _isPostingReceipt;
        private set
        {
            if (SetProperty(ref _isPostingReceipt, value)) CommandManager.InvalidateRequerySuggested();
        }
    }
    public bool IsNewSupplierFormOpen { get => _isNewSupplierFormOpen; set => SetProperty(ref _isNewSupplierFormOpen, value); }
    public bool IsPaySupplierFormOpen { get => _isPaySupplierFormOpen; set => SetProperty(ref _isPaySupplierFormOpen, value); }
    public LookupOption? SelectedSupplier
    {
        get => _selectedSupplier;
        set
        {
            if (!SetProperty(ref _selectedSupplier, value)) return;
            CommandManager.InvalidateRequerySuggested();
            if (IsPaySupplierFormOpen)
                _ = LoadSelectedSupplierBalanceAsync();
        }
    }
    public ProductUnitOption? SelectedProductUnit
    {
        get => _selectedProductUnit;
        set
        {
            if (SetProperty(ref _selectedProductUnit, value)) CommandManager.InvalidateRequerySuggested();
        }
    }
    public PurchaseInvoiceRow? SelectedInvoice
    {
        get => _selectedInvoice;
        set
        {
            if (SetProperty(ref _selectedInvoice, value))
            {
                DisplayedInvoice = null;
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }
    public PurchaseInvoiceRow? DisplayedInvoice
    {
        get => _displayedInvoice;
        private set => SetProperty(ref _displayedInvoice, value);
    }
    public PurchaseDraftLine? SelectedReceiptLine
    {
        get => _selectedReceiptLine;
        set
        {
            if (SetProperty(ref _selectedReceiptLine, value)) CommandManager.InvalidateRequerySuggested();
        }
    }
    public decimal ReceiptTotal => ReceiptLines.Sum(line => line.LineTotal ?? 0m);
    private string _cashInput = "0";
    public string CashInput
    {
        get => _cashInput;
        set { if (SetProperty(ref _cashInput, value)) ReceiptAmountsChanged(null, null); }
    }
    private decimal CashPaid => decimal.TryParse(CashInput.Trim(), NumberStyles.AllowDecimalPoint,
        CultureInfo.CurrentCulture, out var amount) && decimal.Round(amount, 2) == amount ? amount : -1m;
    public decimal? ReceiptDue => CashPaid >= 0 && CashPaid <= ReceiptTotal ? ReceiptTotal - CashPaid : null;
    public bool HasInvalidReceipt => ReceiptDue == null || ReceiptLines.Any(line => line.LineTotal is null) || ReceiptTotal > PurchaseReceiptLine.MaxAmount;
    public string NewSupplierCode { get => _newSupplierCode; set => SetProperty(ref _newSupplierCode, value); }
    public string NewSupplierName { get => _newSupplierName; set => SetProperty(ref _newSupplierName, value); }
    public string NewSupplierPhone { get => _newSupplierPhone; set => SetProperty(ref _newSupplierPhone, value); }
    public LookupOption? SelectedPaymentMethodOption { get => _selectedPaymentMethodOption; set => SetProperty(ref _selectedPaymentMethodOption, value); }
    public decimal SupplierPaymentAmount { get => _supplierPaymentAmount; set => SetProperty(ref _supplierPaymentAmount, value); }
    public decimal SelectedSupplierBalance { get => _selectedSupplierBalance; set => SetProperty(ref _selectedSupplierBalance, value); }
    public string StatusMessage { get => _statusMessage; set => SetProperty(ref _statusMessage, value); }

    public ObservableCollection<PurchaseInvoiceRow> Invoices { get; } = [];
    public ObservableCollection<PurchaseDraftLine> ReceiptLines { get; } = [];
    public ObservableCollection<PostedPurchaseLine> InvoiceLines { get; } = [];
    public ObservableCollection<LookupOption> Suppliers { get; } = [];
    public ObservableCollection<ProductUnitOption> ProductUnits { get; } = [];
    public ObservableCollection<LookupOption> PaymentMethods { get; } = [];

    public LotService Lots => new(_dbFactory,_auth);
    public ICommand RefreshCommand { get; }
    public ICommand OpenReceiveFormCommand { get; }
    public ICommand OpenSupplierFormCommand { get; }
    public ICommand OpenPaySupplierFormCommand { get; }
    public ICommand GenerateSupplierCodeCommand { get; }
    public ICommand CancelFormsCommand { get; }
    public ICommand AddReceiptLineCommand { get; }
    public ICommand RemoveReceiptLineCommand { get; }
    public ICommand ViewInvoiceLinesCommand { get; }
    public ICommand ReceivePurchaseCommand { get; }
    public ICommand SaveSupplierCommand { get; }
    public ICommand PaySupplierCommand { get; }

    public async Task LoadAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var isAr = Loc.Instance.IsArabic;

        var suppliers = await db.Suppliers.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
            .Select(x => new LookupOption(x.Id, isAr ? (x.NameAr ?? x.Name) : x.Name)).ToListAsync();
        var selectedSupplierId = SelectedSupplier?.Id;
        Suppliers.Clear();
        foreach (var s in suppliers) Suppliers.Add(s);
        SelectedSupplier = Suppliers.FirstOrDefault(s => s.Id == selectedSupplierId) ?? Suppliers.FirstOrDefault();

        var methods = await db.PaymentMethods.AsNoTracking().Where(x => x.IsActive && x.MethodType != PaymentMethodType.CustomerCredit)
            .Select(x => new LookupOption(x.Id, isAr ? (x.NameAr ?? x.Name) : x.Name)).ToListAsync();
        PaymentMethods.Clear();
        foreach (var m in methods) PaymentMethods.Add(m);
        SelectedPaymentMethodOption ??= PaymentMethods.FirstOrDefault();

        var productUnits = await db.ProductUnits.AsNoTracking()
            .Include(x => x.Product).Include(x => x.Unit)
            .Where(x => x.IsActive && x.IsPurchaseUnit && x.Product.IsActive && x.Unit.IsActive)
            .OrderBy(x => x.Product.Name)
            .ThenBy(x => x.Id)
            .Select(x => new ProductUnitOption(x.Id, x.ProductId, $"{(isAr ? (x.Product.NameAr ?? x.Product.Name) : x.Product.Name)} ({(isAr ? (x.Unit.NameAr ?? x.Unit.Name) : x.Unit.Name)})", x.DefaultPurchasePrice))
            .ToListAsync();
        var selectedUnitId = SelectedProductUnit?.ProductUnitId;
        ProductUnits.Clear();
        foreach (var pu in productUnits) ProductUnits.Add(pu);
        SelectedProductUnit = ProductUnits.FirstOrDefault(p => p.ProductUnitId == selectedUnitId);

        var net = await db.SupplierDues().OrderByDescending(i => i.Id).Take(50).ToDictionaryAsync(i=>i.Id, i=>i.GrandTotal);
        var invoices = await db.PurchaseInvoices.AsNoTracking()
            .Include(x => x.Supplier)
            .OrderByDescending(x => x.Id)
            .Take(50)
            .Select(x => new
            {
                x.Id,
                x.InvoiceNumber,
                SupplierName = isAr ? (x.Supplier.NameAr ?? x.Supplier.Name) : x.Supplier.Name,
                x.InvoiceDateUtc,
                x.GrandTotal,
                x.PaidTotal,
                x.Status,
                LineCount = x.Lines.Count
            }).ToListAsync();

        Invoices.Clear();
        foreach (var inv in invoices)
        {
            Invoices.Add(new PurchaseInvoiceRow(
                inv.Id,
                inv.InvoiceNumber,
                inv.SupplierName,
                inv.InvoiceDateUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                inv.GrandTotal,
                inv.PaidTotal,
                Math.Max(0, net.GetValueOrDefault(inv.Id, inv.GrandTotal) - inv.PaidTotal),
                Loc.Instance[$"Document{inv.Status}"],
                inv.LineCount));
        }
    }

    private async Task OpenSupplierFormAsync()
    {
        IsReceiveFormOpen = false;
        IsPaySupplierFormOpen = false;
        NewSupplierName = string.Empty;
        NewSupplierPhone = string.Empty;
        StatusMessage = string.Empty;
        NewSupplierCode = await _codeGen.NextSupplierCodeAsync();
        IsNewSupplierFormOpen = true;
    }

    private async Task OpenPaySupplierFormAsync()
    {
        _pendingPayment = null;
        IsReceiveFormOpen = false;
        IsNewSupplierFormOpen = false;
        StatusMessage = string.Empty;
        SelectedSupplier ??= Suppliers.FirstOrDefault();
        SelectedPaymentMethodOption ??= PaymentMethods.FirstOrDefault();
        IsPaySupplierFormOpen = true;
        await LoadSelectedSupplierBalanceAsync();
    }

    private async Task LoadSelectedSupplierBalanceAsync()
    {
        if (SelectedSupplier is null)
        {
            SelectedSupplierBalance = 0m;
            SupplierPaymentAmount = 0m;
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync();
        var openDue = await db.SupplierDues()
            .Where(pi => pi.SupplierId == SelectedSupplier.Id && pi.GrandTotal > pi.PaidTotal)
            .SumAsync(pi => (decimal?)(pi.GrandTotal - pi.PaidTotal)) ?? 0m;

        SelectedSupplierBalance = openDue;
        SupplierPaymentAmount = openDue;
    }

    private async Task GenerateSupplierCodeAsync()
    {
        NewSupplierCode = await _codeGen.NextSupplierCodeAsync();
    }

    private void OpenReceiveForm()
    {
        IsNewSupplierFormOpen = false;
        IsPaySupplierFormOpen = false;
        IsReceiveFormOpen = true;
        StatusMessage = string.Empty;
    }

    private void CancelForms()
    {
        if (IsReceiveFormOpen) ClearReceipt();
        IsReceiveFormOpen = false;
        IsNewSupplierFormOpen = false;
        IsPaySupplierFormOpen = false;
        StatusMessage = string.Empty;
    }

    private void AddReceiptLine()
    {
        if (SelectedProductUnit is not { } unit) return;
        var row = new PurchaseDraftLine(unit);
        row.PropertyChanged += ReceiptAmountsChanged;
        ReceiptLines.Add(row);
        SelectedReceiptLine = row;
        SelectedProductUnit = null;
        ReceiptAmountsChanged(null, null);
    }

    private void RemoveReceiptLine()
    {
        if (SelectedReceiptLine is not { } line || !ReceiptLines.Remove(line)) return;
        line.PropertyChanged -= ReceiptAmountsChanged;
        SelectedReceiptLine = null;
        ReceiptAmountsChanged(null, null);
    }

    private void ClearReceipt()
    {
        foreach (var line in ReceiptLines) line.PropertyChanged -= ReceiptAmountsChanged;
        ReceiptLines.Clear();
        SelectedReceiptLine = null;
        _pendingReceipt = null;
        CashInput = "0";
        SelectedProductUnit = null;
        ReceiptAmountsChanged(null, null);
    }

    private void ReceiptAmountsChanged(object? sender, PropertyChangedEventArgs? e)
    {
        OnPropertyChanged(nameof(ReceiptTotal));
        OnPropertyChanged(nameof(ReceiptDue));
        OnPropertyChanged(nameof(HasInvalidReceipt));
        CommandManager.InvalidateRequerySuggested();
    }

    private async Task ViewInvoiceLinesAsync()
    {
        if (SelectedInvoice is not { } selected) return;
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var isAr = Loc.Instance.IsArabic;
            var lines = await db.PurchaseInvoiceLines.AsNoTracking().Where(line => line.PurchaseInvoiceId == selected.Id)
                .OrderBy(line => line.Id)
                .Select(line => new PostedPurchaseLine(isAr ? line.Product.NameAr ?? line.Product.Name : line.Product.Name,
                    line.ConversionToBaseSnapshot > 1 ? (isAr ? "عبوة × " : "Pack × ") + line.ConversionToBaseSnapshot :
                        isAr ? line.ProductUnit.Unit.NameAr ?? line.ProductUnit.Unit.Name : line.ProductUnit.Unit.Name,
                    line.Quantity, line.UnitCost, line.LineTotal)).ToListAsync();
            if (SelectedInvoice != selected) return;
            InvoiceLines.Clear();
            foreach (var line in lines) InvoiceLines.Add(line);
            DisplayedInvoice = selected;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private async Task ReceivePurchaseAsync()
    {
        if (!IsReceiveFormOpen || IsPostingReceipt || SelectedSupplier is not { } supplier
            || ReceiptLines.Count == 0 || HasInvalidReceipt) return;

        var lines = ReceiptLines.Select(row => row.ReceiptLine!).ToArray();
        if (_pendingReceipt is not { } pending || pending.SupplierId != supplier.Id || pending.Paid != CashPaid || !pending.Lines.SequenceEqual(lines))
            _pendingReceipt = new PendingPurchaseReceipt(supplier.Id, lines, Guid.NewGuid(), CashPaid);

        IsPostingReceipt = true;
        StatusMessage = string.Empty;
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var warehouse = await db.Warehouses.SingleOrDefaultAsync(x => x.IsDefault && x.IsActive);
            if (warehouse is null)
            {
                StatusMessage = Loc.Instance["ReceiptNoWarehouse"];
                return;
            }
            await _auth.EnsureCurrentAsync(AppRole.Manager, "Purchase");
            var workflow = new PhaseOneWorkflow(db, _auth.CurrentUserId);

            var result = await workflow.ReceivePurchaseAsync(supplier.Id, warehouse.Id, lines, _pendingReceipt.OperationId,
                cashPaid: _pendingReceipt.Paid);

            ClearReceipt();
            IsReceiveFormOpen = false;
            StatusMessage = string.Format(CultureInfo.CurrentCulture, Loc.Instance["ReceiptPosted"], result.InvoiceNumber, lines.Length, result.Total);
            try
            {
                await LoadAsync();
                SelectedInvoice = Invoices.FirstOrDefault(i => i.Id == result.InvoiceId);
            }
            catch (Exception ex)
            {
                StatusMessage += $" ({ex.Message})";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message is "ReceiptShift" or "ReceiptCash" ? Loc.Instance[ex.Message] : ex.Message;
        }
        finally
        {
            IsPostingReceipt = false;
        }
    }

    private async Task SaveSupplierAsync()
    {
        var isAr = Loc.Instance.IsArabic;
        if (string.IsNullOrWhiteSpace(NewSupplierCode))
        {
            StatusMessage = isAr ? "يرجى إدخال كود المورد" : "Supplier code is required.";
            return;
        }
        if (string.IsNullOrWhiteSpace(NewSupplierName))
        {
            StatusMessage = isAr ? "يرجى إدخال اسم المورد" : "Supplier name is required.";
            return;
        }

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var trimmedCode = NewSupplierCode.Trim();
            if (await db.Suppliers.AnyAsync(s => s.SupplierCode == trimmedCode))
            {
                StatusMessage = isAr
                    ? $"الكود {trimmedCode} موجود بالفعل — يمكنك تغييره يدوياً"
                    : $"Code {trimmedCode} already exists — please change it.";
                return;
            }

            var supplier = new Supplier(trimmedCode, NewSupplierName.Trim(), isAr ? NewSupplierName.Trim() : null);
            supplier.UpdateContact(NewSupplierPhone);
            db.Suppliers.Add(supplier);
            await _auth.EnsureCurrentAsync(AppRole.Manager, "CreateSupplier");
            db.AuditEntries.Add(new AuditEntry("Desktop", "CreateSupplier", trimmedCode, _auth.CurrentUserId));
            await db.SaveChangesAsync();

            NewSupplierCode = string.Empty;
            NewSupplierName = string.Empty;
            NewSupplierPhone = string.Empty;
            IsNewSupplierFormOpen = false;
            StatusMessage = isAr
                ? $"✔ تم حفظ المورد {supplier.NameAr ?? supplier.Name} بكود {supplier.SupplierCode}"
                : $"✔ Supplier '{supplier.Name}' saved with code {supplier.SupplierCode}";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }


    private async Task PaySupplierAsync()
    {
        if (!IsPaySupplierFormOpen || SelectedSupplier is not { } supplier || SelectedPaymentMethodOption is not { } method)
            return;

        var amount = SupplierPaymentAmount;
        var request = new AccountPaymentRequest(supplier.Id, method.Id, amount, _pendingPayment?.OperationId ?? Guid.NewGuid());
        if (_pendingPayment is not null && _pendingPayment != request)
            request = request with { OperationId = Guid.NewGuid() };
        _pendingPayment = request;

        string number;
        try
        {
            number = await _financialPosting.PaySupplierAsync(request);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            return;
        }

        _pendingPayment = null;
        IsPaySupplierFormOpen = false;
        StatusMessage = Loc.Instance.IsArabic
            ? $"تم سداد {amount:N2} للمورد {supplier.Name} | إيصال: {number}"
            : $"Paid {amount:N2} to {supplier.Name} | Receipt: {number}";
        try
        {
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage += $" ({ex.Message})";
        }
    }
    private sealed record PendingPurchaseReceipt(long SupplierId, IReadOnlyList<PurchaseReceiptLine> Lines, Guid OperationId, decimal Paid);
}

public sealed record PurchaseInvoiceRow(long Id, string InvoiceNumber, string Supplier, string DateDisplay, decimal Total, decimal Paid, decimal Balance, string Status, int LineCount);
public sealed record PostedPurchaseLine(string Product, string Unit, decimal Quantity, decimal UnitCost, decimal Total);
public sealed record ProductUnitOption(long ProductUnitId, long ProductId, string DisplayName, decimal? DefaultCost);

public sealed class PurchaseDraftLine(ProductUnitOption unit) : ViewModelBase
{
    private string _quantity = "1";
    private string _unitCost = unit.DefaultCost?.ToString("0.00##", CultureInfo.CurrentCulture) ?? string.Empty;
    public string Product => unit.DisplayName;
    public string Quantity
    {
        get => _quantity;
        set
        {
            if (SetProperty(ref _quantity, value)) OnPropertyChanged(nameof(LineTotal));
        }
    }
    public string UnitCost
    {
        get => _unitCost;
        set
        {
            if (SetProperty(ref _unitCost, value)) OnPropertyChanged(nameof(LineTotal));
        }
    }
    private string _batch = "", _pack = "1", _expiry = "";
    public string Batch { get => _batch; set => SetProperty(ref _batch, value); }
    public string Pack { get => _pack; set { if (SetProperty(ref _pack, value)) OnPropertyChanged(nameof(LineTotal)); } }
    public string Expiry { get => _expiry; set { if (SetProperty(ref _expiry, value)) OnPropertyChanged(nameof(LineTotal)); } }

    public PurchaseReceiptLine? ReceiptLine
    {
        get
        {
            const NumberStyles style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;
            if (!decimal.TryParse(Quantity.Trim(), style, CultureInfo.CurrentCulture, out var quantity)
                || !decimal.TryParse(UnitCost.Trim(), style, CultureInfo.CurrentCulture, out var cost)) return null;
            if (!int.TryParse(Pack, out var pack)) return null;
            DateTime? expiry = null;
            if (!string.IsNullOrWhiteSpace(Expiry))
            {
                if (!DateTime.TryParseExact(Expiry.Trim(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)
                    || date < DateTime.Today) return null;
                expiry = date;
            }
            var result = new PurchaseReceiptLine(unit.ProductId, unit.ProductUnitId, quantity, cost, pack,
                string.IsNullOrWhiteSpace(Batch) ? null : Batch.Trim(), expiry);
            return result.HasValidAmounts ? result : null;
        }
    }
    public decimal? LineTotal => ReceiptLine is { } line ? decimal.Round(line.Quantity * line.UnitCost, 2) : null;
}
