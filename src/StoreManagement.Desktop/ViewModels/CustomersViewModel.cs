using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.Services;
using StoreManagement.Domain.Customers;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Services;
using StoreManagement.Domain.Sales;

namespace StoreManagement.Desktop.ViewModels;

public sealed class CustomersViewModel : ViewModelBase
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly CodeGeneratorService _codeGen;
    private readonly FinancialPostingService _financialPosting;
    private AccountPaymentRequest? _pendingPayment;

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
        FinancialPostingService financialPosting)
    {
        _dbFactory = dbFactory;
        _financialPosting = financialPosting;
        _codeGen   = codeGen;

        RefreshCommand           = new AsyncRelayCommand(LoadAsync);
        OpenNewFormCommand       = new AsyncRelayCommand(OpenNewFormAsync);
        CancelNewFormCommand     = new RelayCommand(CancelForm);
        SaveNewCustomerCommand   = new AsyncRelayCommand(SaveNewCustomerAsync);
        GenerateCodeCommand      = new AsyncRelayCommand(GenerateCodeAsync);
        OpenPaymentPanelCommand  = new AsyncRelayCommand(OpenPaymentPanelAsync, () => SelectedCustomerRow is not null);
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
            .Include(x => x.CustomerType)
            .Include(x => x.CreditTerms)
            .OrderBy(x => x.Name)
            .ToListAsync();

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
                isAr ? (c.IsActive ? "نشط" : "موقوف") : (c.IsActive ? "Active" : "Inactive")));
        }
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

        await LoadOpenInvoicesAsync(SelectedCustomerRow.Id);
        IsPaymentPanelOpen = true;
    }

    private async Task LoadOpenInvoicesAsync(long customerId)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var invoices = await db.SalesInvoices
            .AsNoTracking()
            .Where(si => si.CustomerId == customerId && si.Status == SalesDocumentStatus.Posted && si.GrandTotal > si.PaidTotal)
            .OrderBy(si => si.InvoiceDateUtc)
            .Select(si => new
            {
                si.InvoiceNumber,
                si.InvoiceDateUtc,
                si.GrandTotal,
                si.PaidTotal
            })
            .ToListAsync();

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
        var request = new AccountPaymentRequest(customer.Id, method.Id, amount, _pendingPayment?.OperationId ?? Guid.NewGuid());
        if (_pendingPayment is not null && _pendingPayment != request)
            request = request with { OperationId = Guid.NewGuid() };
        _pendingPayment = request;

        string number;
        try
        {
            number = await _financialPosting.CollectCustomerPaymentAsync(request);
        }
        catch (Exception ex)
        {
            PaymentStatusMessage = ex.Message;
            return;
        }

        _pendingPayment = null;
        ClosePaymentPanel();
        StatusMessage = Loc.Instance.IsArabic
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
    decimal CreditLimit, decimal Balance, string Status);

public sealed record OpenInvoiceRow(
    string InvoiceNumber, string Date,
    decimal Total, decimal Paid, decimal Remaining);
