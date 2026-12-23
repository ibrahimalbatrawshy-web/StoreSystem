using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.Services;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Domain.Cash;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Services;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Domain.Audit;
using StoreManagement.Domain.Sales;

namespace StoreManagement.Desktop.ViewModels;

public sealed class CustomersViewModel : ViewModelBase
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly CodeGeneratorService _codeGen;
    private readonly FinancialPostingService _financialPosting;
    private readonly IAuthorizationService _auth;
    private AccountPaymentRequest? _pendingPayment;
    private string _accountName = "";
    private int _accountKind;
    private string _shiftSummary = "";
    public string AccountName { get => _accountName; set => SetProperty(ref _accountName, value); }
    public int AccountKind { get => _accountKind; set => SetProperty(ref _accountKind, value); }
    public string ShiftSummary { get => _shiftSummary; private set => SetProperty(ref _shiftSummary, value); }
    public decimal Receivable => Customers.Where(c => !c.IsSupplier && c.Balance > 0).Sum(c => c.Balance);
    public decimal Payable => Customers.Where(c => c.IsSupplier).Sum(c => c.Balance);
    public string PaymentLabel => Loc.Instance[SelectedCustomerRow?.IsSupplier == true ? "PaySupplier" : "CollectPayment"];
    public ICommand AddAccountCommand { get; }

    // ── New Customer form ─────────────────────────────────────────────────────
    private bool _isNewFormOpen;
    private string _newCode = string.Empty;
    private string _newName = string.Empty;
    private string _newPhone = string.Empty;
    private string _newEmail = string.Empty;
    private decimal _newCreditLimit;
    private LookupOption? _selectedType;
    private LookupOption? _selectedTerms;
    private string _statusMessage = string.Empty;

    // ── Payment panel ─────────────────────────────────────────────────────────
    private CustomerListRow? _selectedCustomerRow;
    private bool _isPaymentPanelOpen;
    private decimal _paymentAmount;
    private LookupOption? _selectedPaymentMethodOption;
    private string _paymentStatusMessage = string.Empty;

    public CustomersViewModel(
        IDbContextFactory<StoreDbContext> dbFactory,
        CodeGeneratorService codeGen,
        FinancialPostingService financialPosting, IAuthorizationService auth)
    {
        _dbFactory = dbFactory;
        _financialPosting = financialPosting;
        _auth = auth;
        _codeGen   = codeGen;

        RefreshCommand           = new AsyncRelayCommand(LoadAsync);
        AddAccountCommand        = new AsyncRelayCommand(AddAccountAsync);
        OpenNewFormCommand       = new AsyncRelayCommand(OpenNewFormAsync);
        CancelNewFormCommand     = new RelayCommand(CancelForm);
        SaveNewCustomerCommand   = new AsyncRelayCommand(SaveNewCustomerAsync);
        GenerateCodeCommand      = new AsyncRelayCommand(GenerateCodeAsync);
        OpenPaymentPanelCommand  = new AsyncRelayCommand(OpenPaymentPanelAsync, () => SelectedCustomerRow is { IsActive: true, Balance: > 0 });
        ClosePaymentPanelCommand = new RelayCommand(ClosePaymentPanel);
        CollectPaymentCommand    = new AsyncRelayCommand(CollectPaymentAsync);
    }

    // ── Form visibility ───────────────────────────────────────────────────────
    public bool IsNewFormOpen
    {
        get => _isNewFormOpen;
        set => SetProperty(ref _isNewFormOpen, value);
    }

    // ── Form fields ───────────────────────────────────────────────────────────
    public string NewCode
    {
        get => _newCode;
        set => SetProperty(ref _newCode, value);
    }

    public string NewName
    {
        get => _newName;
        set => SetProperty(ref _newName, value);
    }

    public string NewPhone
    {
        get => _newPhone;
        set => SetProperty(ref _newPhone, value);
    }

    public string NewEmail
    {
        get => _newEmail;
        set => SetProperty(ref _newEmail, value);
    }

    public decimal NewCreditLimit
    {
        get => _newCreditLimit;
        set => SetProperty(ref _newCreditLimit, value);
    }

    public LookupOption? SelectedType
    {
        get => _selectedType;
        set => SetProperty(ref _selectedType, value);
    }

    public LookupOption? SelectedTerms
    {
        get => _selectedTerms;
        set => SetProperty(ref _selectedTerms, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    // ── DataGrid selection ────────────────────────────────────────────────────
    public CustomerListRow? SelectedCustomerRow
    {
        get => _selectedCustomerRow;
        set
        {
            if (SetProperty(ref _selectedCustomerRow, value))
            {
                OnPropertyChanged(nameof(PaymentLabel));
                // Close payment panel when user selects a different customer
                if (_isPaymentPanelOpen)
                    ClosePaymentPanel();
            }
        }
    }

    // ── Payment panel state ───────────────────────────────────────────────────
    public bool IsPaymentPanelOpen
    {
        get => _isPaymentPanelOpen;
        set => SetProperty(ref _isPaymentPanelOpen, value);
    }

    public decimal PaymentAmount
    {
        get => _paymentAmount;
        set => SetProperty(ref _paymentAmount, value);
    }

    public LookupOption? SelectedPaymentMethodOption
    {
        get => _selectedPaymentMethodOption;
        set => SetProperty(ref _selectedPaymentMethodOption, value);
    }

    public string PaymentStatusMessage
    {
        get => _paymentStatusMessage;
        set => SetProperty(ref _paymentStatusMessage, value);
    }

    // ── Collections ───────────────────────────────────────────────────────────
    public ObservableCollection<CustomerListRow>  Customers          { get; } = [];
    public ObservableCollection<LookupOption>     CustomerTypes      { get; } = [];
    public ObservableCollection<LookupOption>     CreditTermsList    { get; } = [];
    public ObservableCollection<OpenInvoiceRow>   OpenInvoices       { get; } = [];
    public ObservableCollection<LookupOption>     PaymentMethods     { get; } = [];

    // ── Commands ──────────────────────────────────────────────────────────────
    public ICommand RefreshCommand           { get; }
    public ICommand OpenNewFormCommand       { get; }
    public ICommand CancelNewFormCommand     { get; }
    public ICommand SaveNewCustomerCommand   { get; }
    public ICommand GenerateCodeCommand      { get; }
    public ICommand OpenPaymentPanelCommand  { get; }
    public ICommand ClosePaymentPanelCommand { get; }
    public ICommand CollectPaymentCommand    { get; }

    // ── Load ──────────────────────────────────────────────────────────────────
    public async Task LoadAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var isAr = Loc.Instance.IsArabic;
        var session = await CashDrawer.OpenSessions(db).Select(s => (long?)s.Id).SingleOrDefaultAsync();
        if (session is long sessionId)
        {
            var count = await db.SalesInvoices.CountAsync(i => i.CashSessionId == sessionId && i.Status == SalesDocumentStatus.Posted);
            var net = await CashDrawer.ShiftMovements(db, sessionId)
                .SumAsync(t => (decimal?)(t.Direction == CashDirection.In ? t.Amount : -t.Amount)) ?? 0m;
            ShiftSummary = isAr ? $"الوردية الحالية   •   الفواتير {count}   •   صافي حركة النقدية {net:N2} ج.م"
                                : $"Current shift   •   Invoices: {count}   •   Net cash flow EGP {net:N2}";
        }
        else ShiftSummary = isAr ? "لا توجد وردية مفتوحة" : "No open shift";

        CustomerTypes.Clear();
        var types = await db.CustomerTypes.AsNoTracking().Where(x => x.IsActive)
            .Select(x => new LookupOption(x.Id, isAr ? (x.NameAr ?? x.Name) : x.Name)).ToListAsync();
        foreach (var t in types) CustomerTypes.Add(t);
        SelectedType ??= CustomerTypes.FirstOrDefault();

        CreditTermsList.Clear();
        var terms = await db.CreditTerms.AsNoTracking().Where(x => x.IsActive)
            .Select(x => new LookupOption(x.Id, isAr ? (x.NameAr ?? x.Name) : x.Name)).ToListAsync();
        foreach (var t in terms) CreditTermsList.Add(t);
        SelectedTerms ??= CreditTermsList.FirstOrDefault();

        PaymentMethods.Clear();
        var methods = await db.PaymentMethods.AsNoTracking().Where(x => x.IsActive && x.MethodType != PaymentMethodType.CustomerCredit)
            .Select(x => new LookupOption(x.Id, isAr ? (x.NameAr ?? x.Name) : x.Name)).ToListAsync();
        foreach (var m in methods) PaymentMethods.Add(m);
        SelectedPaymentMethodOption ??= PaymentMethods.FirstOrDefault();

        var balances = await db.CustomerTransactions
            .AsNoTracking()
            .GroupBy(x => x.CustomerId)
            .Select(g => new { CustomerId = g.Key, Balance = g.Sum(x => x.Debit - x.Credit) })
            .ToDictionaryAsync(x => x.CustomerId, x => x.Balance);

        var rows = await db.Customers
            .AsNoTracking()
            .Where(c => !c.IsWalkIn)
            .Include(x => x.CustomerType)
            .Include(x => x.CreditTerms)
            .OrderBy(x => x.Name)
            .ToListAsync();

        var suppliers = await db.Suppliers.AsNoTracking().OrderBy(s => s.Name)
            .Select(s => new { s.Id, s.SupplierCode, s.Name, s.NameAr, s.IsActive }).ToListAsync();
        var dues = await db.PurchaseInvoices.AsNoTracking()
            .Where(i => i.Status == PurchaseDocumentStatus.Posted && i.GrandTotal > i.PaidTotal)
            .GroupBy(i => i.SupplierId)
            .Select(g => new { Id = g.Key, Due = g.Sum(i => i.GrandTotal - i.PaidTotal) })
            .ToDictionaryAsync(x => x.Id, x => x.Due);
        SelectedCustomerRow = null;
        Customers.Clear();
        foreach (var c in rows)
        {
            balances.TryGetValue(c.Id, out var bal);
            var nameDisplay = isAr ? (c.NameAr ?? c.Name) : c.Name;
            var typeDisplay = isAr ? (c.CustomerType.NameAr ?? c.CustomerType.Name) : c.CustomerType.Name;
            Customers.Add(new CustomerListRow(
                c.Id,
                c.CustomerCode,
                nameDisplay,
                typeDisplay,
                c.CreditTerms is null ? "-" : (isAr ? (c.CreditTerms.NameAr ?? c.CreditTerms.Name) : c.CreditTerms.Name),
                c.CreditLimit,
                c.OpeningBalance + bal,
                isAr ? (c.IsActive ? "نشط" : "موقوف") : (c.IsActive ? "Active" : "Inactive"), false, c.IsActive));
        }
        foreach (var s in suppliers)
            Customers.Add(new CustomerListRow(s.Id, s.SupplierCode, isAr ? s.NameAr ?? s.Name : s.Name,
                Loc.Instance["BookSupplier"], "-", null, dues.GetValueOrDefault(s.Id),
                isAr ? (s.IsActive ? "نشط" : "موقوف") : (s.IsActive ? "Active" : "Inactive"), true, s.IsActive));
        OnPropertyChanged(nameof(Receivable));
        OnPropertyChanged(nameof(Payable));
        OnPropertyChanged(nameof(PaymentLabel));
    }

    private async Task AddAccountAsync()
    {
        var name = AccountName.Trim();
        var kind = AccountKind;
        var ar = Loc.Instance.IsArabic;
        if (name.Length is 0 or > 200 || kind is < 0 or > 2)
        {
            StatusMessage = Loc.Instance["BookHint"];
            return;
        }

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var duplicate = kind == 2
                ? await db.Suppliers.AnyAsync(s => s.Name == name || s.NameAr == name)
                : await db.Customers.AnyAsync(c => c.Name == name || c.NameAr == name);
            if (duplicate)
            {
                StatusMessage = ar ? "الاسم موجود بالفعل، اختر اسمًا مميزًا" : "Choose a distinct account name.";
                return;
            }
            if (kind == 2)
            {
                db.Suppliers.Add(new Supplier(await _codeGen.NextSupplierCodeAsync(), name, ar ? name : null));
                db.AuditEntries.Add(new AuditEntry("Desktop", "CreateSupplier", name[..Math.Min(100, name.Length)], _auth.CurrentUserId));
            }
            else
            {
                var code = kind == 1 ? "COMPANY" : "RETAIL";
                var type = await db.CustomerTypes.SingleOrDefaultAsync(t => t.Code == code)
                    ?? (kind == 1 ? new CustomerType(code, "Company", "شركة مشترية") : new CustomerType(code, "Retail Customer", "عميل تجزئة"));
                if (!type.IsActive)
                {
                    StatusMessage = ar ? "نوع الحساب موقوف" : "This customer type is inactive.";
                    return;
                }
                db.Customers.Add(new Customer(await _codeGen.NextCustomerCodeAsync(), name, type, nameAr: ar ? name : null));
                db.AuditEntries.Add(new AuditEntry("Desktop", "CreateCustomer", name[..Math.Min(100, name.Length)], _auth.CurrentUserId));
            }
            await _auth.EnsureCurrentAsync(AppRole.Manager, "CreateAccount");
            await db.SaveChangesAsync();
            AccountName = "";
            StatusMessage = ar ? $"تمت إضافة حساب {name}" : $"Added {name}";
            await LoadAsync();
        }
        catch (Exception ex) { StatusMessage = ex.Message; }
    }

    // ── Open form + auto-generate code ────────────────────────────────────────
    private async Task OpenNewFormAsync()
    {
        IsPaymentPanelOpen = false;
        NewName    = string.Empty;
        NewPhone   = string.Empty;
        NewEmail   = string.Empty;
        NewCreditLimit = 0;
        StatusMessage  = string.Empty;
        SelectedType  ??= CustomerTypes.FirstOrDefault();
        SelectedTerms ??= CreditTermsList.FirstOrDefault();

        NewCode = await _codeGen.NextCustomerCodeAsync();
        IsNewFormOpen = true;
    }

    // ── Re-generate code on demand ────────────────────────────────────────────
    private async Task GenerateCodeAsync()
    {
        NewCode = await _codeGen.NextCustomerCodeAsync();
    }

    private void CancelForm()
    {
        IsNewFormOpen = false;
        StatusMessage = string.Empty;
    }

    // ── Save new customer ─────────────────────────────────────────────────────
    private async Task SaveNewCustomerAsync()
    {
        if (string.IsNullOrWhiteSpace(NewName))
        {
            StatusMessage = Loc.Instance.IsArabic ? "يرجى إدخال اسم العميل" : "Customer name is required.";
            return;
        }
        if (string.IsNullOrWhiteSpace(NewCode))
        {
            StatusMessage = Loc.Instance.IsArabic ? "يرجى إدخال كود العميل" : "Customer code is required.";
            return;
        }
        if (SelectedType is null) return;

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            if (await db.Customers.AnyAsync(c => c.CustomerCode == NewCode))
            {
                StatusMessage = Loc.Instance.IsArabic
                    ? $"الكود {NewCode} موجود بالفعل — يمكنك تغييره يدوياً"
                    : $"Code {NewCode} already exists — please change it.";
                return;
            }

            var type  = await db.CustomerTypes.SingleAsync(x => x.Id == SelectedType.Id);
            var terms = SelectedTerms is not null
                ? await db.CreditTerms.SingleAsync(x => x.Id == SelectedTerms.Id)
                : null;

            var customer = new Customer(
                NewCode,
                NewName,
                type,
                terms,
                Loc.Instance.IsArabic ? NewName : null);

            if (NewCreditLimit > 0)
                customer.SetCreditLimit(NewCreditLimit);

            customer.UpdateContact(NewPhone, NewEmail);

            db.Customers.Add(customer);
            await _auth.EnsureCurrentAsync(AppRole.Manager, "CreateCustomer");
            db.AuditEntries.Add(new AuditEntry("Desktop", "CreateCustomer", customer.CustomerCode, _auth.CurrentUserId));
            await db.SaveChangesAsync();

            StatusMessage = Loc.Instance.IsArabic
                ? $"✔ تم حفظ العميل {customer.NameAr ?? customer.Name} بكود {customer.CustomerCode}"
                : $"✔ Customer '{customer.Name}' saved with code {customer.CustomerCode}";

            IsNewFormOpen = false;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    // ── Open payment panel ────────────────────────────────────────────────────
    private async Task OpenPaymentPanelAsync()
    {
        if (SelectedCustomerRow is null) return;

        IsNewFormOpen      = false;
        _pendingPayment = null;
        PaymentAmount      = 0;
        PaymentStatusMessage = string.Empty;
        SelectedPaymentMethodOption ??= PaymentMethods.FirstOrDefault();

        var account = SelectedCustomerRow;
        await LoadOpenInvoicesAsync(account);
        IsPaymentPanelOpen = SelectedCustomerRow == account;
    }

    private async Task LoadOpenInvoicesAsync(CustomerListRow account)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var query = account.IsSupplier
            ? db.PurchaseInvoices.Where(i => i.SupplierId == account.Id && i.Status == PurchaseDocumentStatus.Posted)
                .Select(i => new { i.InvoiceNumber, i.InvoiceDateUtc, i.GrandTotal, i.PaidTotal })
            : db.SalesInvoices.Where(i => i.CustomerId == account.Id && i.Status == SalesDocumentStatus.Posted)
                .Select(i => new { i.InvoiceNumber, i.InvoiceDateUtc,
                    GrandTotal = i.GrandTotal - db.SalesReturns.Where(r => r.OriginalSalesInvoiceId == i.Id &&
                        r.Status == SalesDocumentStatus.Posted).Sum(r => r.GrandTotal), i.PaidTotal });
        var invoices = await query.Where(i => i.GrandTotal > i.PaidTotal).OrderBy(i => i.InvoiceDateUtc).ToListAsync();
        if (SelectedCustomerRow != account) return;

        OpenInvoices.Clear();
        foreach (var inv in invoices)
        {
            OpenInvoices.Add(new OpenInvoiceRow(
                inv.InvoiceNumber,
                inv.InvoiceDateUtc.ToLocalTime().ToString("dd/MM/yyyy"),
                inv.GrandTotal,
                inv.PaidTotal,
                inv.GrandTotal - inv.PaidTotal));
        }

        // Suggest full outstanding amount as default
        PaymentAmount = OpenInvoices.Sum(r => r.Remaining);
    }

    private void ClosePaymentPanel()
    {
        IsPaymentPanelOpen   = false;
        PaymentStatusMessage = string.Empty;
        OpenInvoices.Clear();
    }

    // ── Collect payment ───────────────────────────────────────────────────────

    private async Task CollectPaymentAsync()
    {
        if (!IsPaymentPanelOpen || SelectedCustomerRow is not { } customer || SelectedPaymentMethodOption is not { } method)
            return;

        var amount = PaymentAmount;
        if (amount <= 0 || amount > customer.Balance || decimal.Round(amount, 2) != amount)
        {
            PaymentStatusMessage = Loc.Instance.IsArabic ? "راجع المبلغ، لازم يكون موجب وفي حدود الرصيد." : "Enter a positive amount within the balance, with up to two decimals.";
            return;
        }
        var request = new AccountPaymentRequest(customer.Id, method.Id, amount, _pendingPayment?.OperationId ?? Guid.NewGuid());
        if (_pendingPayment is not null && _pendingPayment != request)
            request = request with { OperationId = Guid.NewGuid() };
        _pendingPayment = request;

        string number;
        try
        {
            number = customer.IsSupplier
                ? await _financialPosting.PaySupplierAsync(request)
                : await _financialPosting.CollectCustomerPaymentAsync(request);
        }
        catch (Exception ex)
        {
            PaymentStatusMessage = ex.Message;
            return;
        }

        _pendingPayment = null;
        ClosePaymentPanel();
        StatusMessage = customer.IsSupplier
            ? $"{Loc.Instance["PaySupplier"]} • {customer.Name} • {amount:N2} • {number}"
            : Loc.Instance.IsArabic
            ? $"تم تسجيل دفعة {amount:N2} من {customer.Name} | رقم الإيصال: {number}"
            : $"Received {amount:N2} from {customer.Name} | Receipt: {number}";
        try
        {
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage += $" ({ex.Message})";
        }
    }
}

public sealed record CustomerListRow(
    long Id, string Code, string Name, string Type, string CreditTerms,
    decimal? CreditLimit, decimal Balance, string Status, bool IsSupplier, bool IsActive);

public sealed record OpenInvoiceRow(
    string InvoiceNumber, string Date,
    decimal Total, decimal Paid, decimal Remaining);
