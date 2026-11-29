using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.Services;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Desktop.ViewModels;

public sealed class PurchasingViewModel : ViewModelBase
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly CodeGeneratorService _codeGen;
    private bool _isReceiveFormOpen;
    private bool _isNewSupplierFormOpen;
    private bool _isPaySupplierFormOpen;
    private LookupOption? _selectedSupplier;
    private ProductUnitOption? _selectedProductUnit;
    private decimal _receiveQuantity = 10m;
    private decimal _receiveUnitCost = 1m;
    private string _newSupplierCode = string.Empty;
    private string _newSupplierName = string.Empty;
    private string _newSupplierPhone = string.Empty;
    private LookupOption? _selectedPaymentMethodOption;
    private decimal _supplierPaymentAmount;
    private decimal _selectedSupplierBalance;
    private string _statusMessage = string.Empty;

    public PurchasingViewModel(
        IDbContextFactory<StoreDbContext> dbFactory,
        CodeGeneratorService codeGen)
    {
        _dbFactory = dbFactory;
        _codeGen = codeGen;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        OpenReceiveFormCommand = new RelayCommand(() => { IsReceiveFormOpen = true; IsNewSupplierFormOpen = false; IsPaySupplierFormOpen = false; });
        OpenSupplierFormCommand = new AsyncRelayCommand(OpenSupplierFormAsync);
        OpenPaySupplierFormCommand = new AsyncRelayCommand(OpenPaySupplierFormAsync);
        GenerateSupplierCodeCommand = new AsyncRelayCommand(GenerateSupplierCodeAsync);
        CancelFormsCommand = new RelayCommand(() => { IsReceiveFormOpen = false; IsNewSupplierFormOpen = false; IsPaySupplierFormOpen = false; });
        ReceivePurchaseCommand = new AsyncRelayCommand(ReceivePurchaseAsync);
        SaveSupplierCommand = new AsyncRelayCommand(SaveSupplierAsync);
        PaySupplierCommand = new AsyncRelayCommand(PaySupplierAsync);
    }

    public bool IsReceiveFormOpen { get => _isReceiveFormOpen; set => SetProperty(ref _isReceiveFormOpen, value); }
    public bool IsNewSupplierFormOpen { get => _isNewSupplierFormOpen; set => SetProperty(ref _isNewSupplierFormOpen, value); }
    public bool IsPaySupplierFormOpen { get => _isPaySupplierFormOpen; set => SetProperty(ref _isPaySupplierFormOpen, value); }
    public LookupOption? SelectedSupplier
    {
        get => _selectedSupplier;
        set
        {
            if (SetProperty(ref _selectedSupplier, value) && IsPaySupplierFormOpen)
                _ = LoadSelectedSupplierBalanceAsync();
        }
    }
    public ProductUnitOption? SelectedProductUnit { get => _selectedProductUnit; set => SetProperty(ref _selectedProductUnit, value); }
    public decimal ReceiveQuantity { get => _receiveQuantity; set => SetProperty(ref _receiveQuantity, value); }
    public decimal ReceiveUnitCost { get => _receiveUnitCost; set => SetProperty(ref _receiveUnitCost, value); }
    public string NewSupplierCode { get => _newSupplierCode; set => SetProperty(ref _newSupplierCode, value); }
    public string NewSupplierName { get => _newSupplierName; set => SetProperty(ref _newSupplierName, value); }
    public string NewSupplierPhone { get => _newSupplierPhone; set => SetProperty(ref _newSupplierPhone, value); }
    public LookupOption? SelectedPaymentMethodOption { get => _selectedPaymentMethodOption; set => SetProperty(ref _selectedPaymentMethodOption, value); }
    public decimal SupplierPaymentAmount { get => _supplierPaymentAmount; set => SetProperty(ref _supplierPaymentAmount, value); }
    public decimal SelectedSupplierBalance { get => _selectedSupplierBalance; set => SetProperty(ref _selectedSupplierBalance, value); }
    public string StatusMessage { get => _statusMessage; set => SetProperty(ref _statusMessage, value); }

    public ObservableCollection<PurchaseInvoiceRow> Invoices { get; } = [];
    public ObservableCollection<LookupOption> Suppliers { get; } = [];
    public ObservableCollection<ProductUnitOption> ProductUnits { get; } = [];
    public ObservableCollection<LookupOption> PaymentMethods { get; } = [];

    public ICommand RefreshCommand { get; }
    public ICommand OpenReceiveFormCommand { get; }
    public ICommand OpenSupplierFormCommand { get; }
    public ICommand OpenPaySupplierFormCommand { get; }
    public ICommand GenerateSupplierCodeCommand { get; }
    public ICommand CancelFormsCommand { get; }
    public ICommand ReceivePurchaseCommand { get; }
    public ICommand SaveSupplierCommand { get; }
    public ICommand PaySupplierCommand { get; }

    public async Task LoadAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var isAr = Loc.Instance.IsArabic;

        var suppliers = await db.Suppliers.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
            .Select(x => new LookupOption(x.Id, isAr ? (x.NameAr ?? x.Name) : x.Name)).ToListAsync();
        Suppliers.Clear();
        foreach (var s in suppliers) Suppliers.Add(s);
        SelectedSupplier ??= Suppliers.FirstOrDefault();

        var methods = await db.PaymentMethods.AsNoTracking().Where(x => x.IsActive)
            .Select(x => new LookupOption(x.Id, isAr ? (x.NameAr ?? x.Name) : x.Name)).ToListAsync();
        PaymentMethods.Clear();
        foreach (var m in methods) PaymentMethods.Add(m);
        SelectedPaymentMethodOption ??= PaymentMethods.FirstOrDefault();

        var productUnits = await db.ProductUnits.AsNoTracking()
            .Include(x => x.Product).Include(x => x.Unit)
            .Where(x => x.IsActive && x.IsPurchaseUnit && x.Product.IsActive)
            .OrderBy(x => x.Product.Name)
            .Select(x => new ProductUnitOption(x.Id, x.ProductId, $"{(isAr ? (x.Product.NameAr ?? x.Product.Name) : x.Product.Name)} ({(isAr ? (x.Unit.NameAr ?? x.Unit.Name) : x.Unit.Name)})"))
            .ToListAsync();
        ProductUnits.Clear();
        foreach (var pu in productUnits) ProductUnits.Add(pu);
        SelectedProductUnit ??= ProductUnits.FirstOrDefault();

        var invoices = await db.PurchaseInvoices.AsNoTracking()
            .Include(x => x.Supplier)
            .OrderByDescending(x => x.Id)
            .Take(50)
            .Select(x => new
            {
                x.InvoiceNumber,
                SupplierName = isAr ? (x.Supplier.NameAr ?? x.Supplier.Name) : x.Supplier.Name,
                x.InvoiceDateUtc,
                x.GrandTotal,
                x.PaidTotal,
                Status = x.Status.ToString()
            }).ToListAsync();

        Invoices.Clear();
        foreach (var inv in invoices)
        {
            Invoices.Add(new PurchaseInvoiceRow(
                inv.InvoiceNumber,
                inv.SupplierName,
                inv.InvoiceDateUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                inv.GrandTotal,
                inv.PaidTotal,
                inv.GrandTotal - inv.PaidTotal,
                inv.Status));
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
        var openDue = await db.PurchaseInvoices
            .AsNoTracking()
            .Where(pi => pi.SupplierId == SelectedSupplier.Id && pi.GrandTotal > pi.PaidTotal)
            .SumAsync(pi => (decimal?)(pi.GrandTotal - pi.PaidTotal)) ?? 0m;

        SelectedSupplierBalance = openDue;
        SupplierPaymentAmount = openDue;
    }

    private async Task GenerateSupplierCodeAsync()
    {
        NewSupplierCode = await _codeGen.NextSupplierCodeAsync();
    }

    private async Task ReceivePurchaseAsync()
    {
        if (SelectedSupplier is null || SelectedProductUnit is null) return;
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var warehouse = await db.Warehouses.FirstAsync(x => x.IsDefault && x.IsActive);
            var workflow = new PhaseOneWorkflow(db);

            var result = await workflow.ReceivePurchaseAsync(
                SelectedSupplier.Id,
                warehouse.Id,
                SelectedProductUnit.ProductId,
                SelectedProductUnit.ProductUnitId,
                ReceiveQuantity,
                ReceiveUnitCost);

            IsReceiveFormOpen = false;
            StatusMessage = $"Purchase received (Invoice #{result.InvoiceId}, Total: {result.Total:N2}).";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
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
        var isAr = Loc.Instance.IsArabic;
        if (SelectedSupplier is null || SelectedPaymentMethodOption is null) return;
        if (SupplierPaymentAmount <= 0)
        {
            StatusMessage = isAr ? "يرجى إدخال مبلغ صحيح" : "Enter a valid payment amount.";
            return;
        }

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var method = await db.PaymentMethods.SingleAsync(pm => pm.Id == SelectedPaymentMethodOption.Id);
            var paymentNumber = await _codeGen.NextSupplierPaymentNumberAsync();
            var now = DateTime.UtcNow;

            var payment = new SupplierPayment(
                paymentNumber,
                SelectedSupplier.Id,
                method,
                SupplierPaymentAmount,
                now);
            db.SupplierPayments.Add(payment);

            var remaining = SupplierPaymentAmount;
            var openInvoices = await db.PurchaseInvoices
                .Where(pi => pi.SupplierId == SelectedSupplier.Id && pi.GrandTotal > pi.PaidTotal)
                .OrderBy(pi => pi.InvoiceDateUtc)
                .ToListAsync();

            foreach (var inv in openInvoices)
            {
                if (remaining <= 0) break;
                var invDue = inv.GrandTotal - inv.PaidTotal;
                var toAllocate = Math.Min(remaining, invDue);
                payment.Allocate(inv.Id, toAllocate);
                inv.RegisterPayment(toAllocate);
                remaining -= toAllocate;
            }

            await db.SaveChangesAsync();

            var currentBal = await db.SupplierTransactions
                .AsNoTracking()
                .Where(t => t.SupplierId == SelectedSupplier.Id)
                .SumAsync(t => (decimal?)(t.Credit - t.Debit)) ?? 0m;

            db.SupplierTransactions.Add(new SupplierTransaction(
                SelectedSupplier.Id,
                SupplierTransactionType.Payment,
                documentType: 2,
                documentId: payment.Id,
                debit: SupplierPaymentAmount,
                credit: 0m,
                runningBalance: currentBal - SupplierPaymentAmount,
                transactionDateUtc: now));

            await db.SaveChangesAsync();

            IsPaySupplierFormOpen = false;
            StatusMessage = isAr
                ? $"✔ تم سداد {SupplierPaymentAmount:N2} ج.م للمورد {SelectedSupplier.Name} | إيصال: {paymentNumber}"
                : $"✔ Paid {SupplierPaymentAmount:N2} EGP to {SelectedSupplier.Name} | Receipt: {paymentNumber}";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }
}

public sealed record PurchaseInvoiceRow(string InvoiceNumber, string Supplier, string DateDisplay, decimal Total, decimal Paid, decimal Balance, string Status);
public sealed record ProductUnitOption(long ProductUnitId, long ProductId, string DisplayName);
