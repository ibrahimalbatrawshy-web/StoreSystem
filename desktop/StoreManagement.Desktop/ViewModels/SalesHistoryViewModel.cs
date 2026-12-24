using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.Services;
using StoreManagement.Domain.Sales;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop.ViewModels;

public sealed class SalesHistoryViewModel : ViewModelBase
{
    private readonly SalesHistoryService _history;
    private readonly ISalesService _sales;
    private readonly ReceiptPrintService _printer;
    private string _query = string.Empty;
    private string _activeQuery = string.Empty;
    private string _status = string.Empty;
    private string _returnHint = string.Empty;
    private InvoiceHistoryRow? _selected;
    private InvoiceHistoryRow? _openInvoice;
    private InvoiceReturnRequest? _pendingReturn;
    private decimal? _remainingCash;
    private decimal _outstanding;
    private bool _busy;
    private bool _hasMore;
    private bool _canReturn;

    public SalesHistoryViewModel(SalesHistoryService history, ISalesService sales, ReceiptPrintService printer)
    {
        _history = history;
        _sales = sales;
        _printer = printer;
        SearchCommand = new AsyncRelayCommand(() => RunAsync(() => LoadPageAsync(append: false)), () => !_busy);
        LoadMoreCommand = new AsyncRelayCommand(() => RunAsync(() => LoadPageAsync(append: true)), () => !_busy && _hasMore);
        OpenCommand = new AsyncRelayCommand(() => RunAsync(OpenAsync), () => !_busy && Selected is not null);
        BackCommand = new RelayCommand(CloseDetails, () => !_busy);
        PrintCommand = new AsyncRelayCommand(() => RunAsync(PrintAsync), () => !_busy
            && OpenInvoice?.Invoice.Status is SalesDocumentStatus.Posted or SalesDocumentStatus.Returned);
        PostReturnCommand = new AsyncRelayCommand(() => RunAsync(PostReturnAsync), () => !_busy && _canReturn && !HasInvalidQuantity
            && Lines.Any(l => l.Quantity is > 0m));
    }

    public ObservableCollection<InvoiceHistoryRow> Invoices { get; } = [];
    public ObservableCollection<InvoiceReturnRow> Lines { get; } = [];
    public ObservableCollection<PostedReturnRow> Returns { get; } = [];
    public ICommand SearchCommand { get; }
    public ICommand LoadMoreCommand { get; }
    public ICommand OpenCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand PrintCommand { get; }
    public ICommand PostReturnCommand { get; }

    public string Query { get => _query; set => SetProperty(ref _query, value); }
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public string ReturnHint { get => _returnHint; private set => SetProperty(ref _returnHint, value); }
    public InvoiceHistoryRow? Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value)) CommandManager.InvalidateRequerySuggested();
        }
    }
    public InvoiceHistoryRow? OpenInvoice
    {
        get => _openInvoice;
        private set
        {
            if (SetProperty(ref _openInvoice, value))
                OnPropertyChanged(nameof(IsDetailsOpen));
        }
    }
    public bool IsDetailsOpen => OpenInvoice is not null;
    public bool CanReturn
    {
        get => _canReturn;
        private set => SetProperty(ref _canReturn, value);
    }
    public bool HasMore
    {
        get => _hasMore;
        private set => SetProperty(ref _hasMore, value);
    }
    public bool HasInvalidQuantity => Lines.Any(l => !l.IsQuantityValid);
    public decimal EstimatedRefund => Lines.Where(l => l.IsQuantityValid && l.Quantity > 0m)
        .Sum(l => l.Line.RefundFor(l.Quantity));

    public Task LoadAsync() => RunAsync(() => LoadPageAsync(append: false));

    private async Task LoadPageAsync(bool append)
    {
        var term = append ? _activeQuery : Query;
        var page = await _history.SearchAsync(term, append ? Invoices[^1].Invoice.Id : null, Loc.Instance.IsArabic);
        if (!append)
        {
            CloseDetails();
            Invoices.Clear();
            _activeQuery = term;
        }
        foreach (var invoice in page.Take(SalesHistoryService.PageSize))
            Invoices.Add(new InvoiceHistoryRow(invoice));
        HasMore = page.Count > SalesHistoryService.PageSize;
    }

    private async Task OpenAsync()
    {
        if (Selected is not { } selected) return;
        var details = await _history.GetReturnsAsync(selected.Invoice.Id);
        ShowDetails(selected, details);
    }

    private void ShowDetails(InvoiceHistoryRow invoice, InvoiceReturns details)
    {
        _outstanding = details.Outstanding;
        _remainingCash = details.RemainingCash;
        ClearLines();
        Returns.Clear();
        foreach (var line in details.Lines)
        {
            var row = new InvoiceReturnRow(line, details.BlockReason is null);
            row.PropertyChanged += OnReturnLineChanged;
            Lines.Add(row);
        }
        foreach (var document in details.Posted)
            Returns.Add(new PostedReturnRow(document));
        CanReturn = details.BlockReason is null && Lines.Any(l => l.CanEdit);
        ReturnHint = details.BlockReason is { } reason ? Loc.Instance[reason]
            : Loc.Instance[CanReturn ? "ReturnEntryHint" : "ReturnAllReturned"];
        OpenInvoice = invoice;
        OnReturnLineChanged(null, new System.ComponentModel.PropertyChangedEventArgs(null));
    }

    private void CloseDetails()
    {
        _pendingReturn = null;
        OpenInvoice = null;
        ClearLines();
        Returns.Clear();
        CanReturn = false;
    }

    private void ClearLines()
    {
        foreach (var line in Lines) line.PropertyChanged -= OnReturnLineChanged;
        Lines.Clear();
    }

    private void OnReturnLineChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasInvalidQuantity));
        OnPropertyChanged(nameof(EstimatedRefund));
        CommandManager.InvalidateRequerySuggested();
    }

    private async Task PrintAsync()
    {
        if (OpenInvoice is not { } row) return;
        var result = await _sales.GetSaleDetailsAsync(row.Invoice.Id, isArabic: Loc.Instance.IsArabic);
        if (result.IsFailure)
        {
            Status = Loc.Instance["HistoryPrintFailed"];
            return;
        }
        if (_printer.PrintSaleReceipt(result.Value, isReprint: true))
            Status = Loc.Instance["HistoryPrinted"];
    }

    private async Task PostReturnAsync()
    {
        if (OpenInvoice is not { } invoice || HasInvalidQuantity) return;
        var items = Lines.Where(l => l.Quantity > 0m)
            .Select(l => new ReturnItemRequest(l.Line.ProductUnitId, l.Quantity, l.Resalable)).ToArray();
        if (items.Length == 0) return;

        var reduction = Math.Min(_outstanding, EstimatedRefund);
        var cash=Math.Min(EstimatedRefund-reduction,_remainingCash??decimal.MaxValue);
        var prompt = string.Format(CultureInfo.CurrentCulture, Loc.Instance["ReturnConfirm"],
            invoice.Invoice.Number, EstimatedRefund, reduction, cash);
        if (_remainingCash.HasValue)
            prompt = Loc.Instance.IsArabic ? $"تأكيد رد {cash:N2} نقدًا و{EstimatedRefund-cash:N2} على جهاز البطاقة الخارجي؟" :
                $"Confirm {cash:N2} cash and {EstimatedRefund-cash:N2} refunded on the external terminal?";
        var owner = Application.Current.MainWindow;
        if (MessageBox.Show(owner, prompt, Loc.Instance["PostReturn"], MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        if (_pendingReturn is not { } previous || previous.InvoiceId != invoice.Invoice.Id
            || previous.ExpectedCash != cash || previous.ExpectedRefund != EstimatedRefund || previous.ExpectedDebtReduction != reduction || !previous.Items.SequenceEqual(items))
            _pendingReturn = new InvoiceReturnRequest(invoice.Invoice.Id, Guid.NewGuid(), items, EstimatedRefund, reduction,cash);

        var result = await _history.PostReturnAsync(_pendingReturn);
        if (result.IsFailure)
        {
            Status = Loc.Instance[result.ErrorCode ?? "HistoryError"];
            return;
        }

        _pendingReturn = null;
        Status = string.Format(CultureInfo.CurrentCulture, Loc.Instance["ReturnSaved"], result.Value.Number, result.Value.Total);
        try
        {
            ShowDetails(invoice, await _history.GetReturnsAsync(invoice.Invoice.Id));
        }
        catch (Exception)
        {
            CanReturn = false;
            Status += " " + Loc.Instance["HistoryRefreshNeeded"];
        }
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        CommandManager.InvalidateRequerySuggested();
        Status = string.Empty;
        try { await action(); }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Invoice history action failed");
            Status = Loc.Instance["HistoryError"];
        }
        finally
        {
            _busy = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }
}

public sealed record InvoiceHistoryRow(InvoiceHistoryItem Invoice)
{
    public string Date => Invoice.DateUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
    public string Status => Loc.Instance[$"Document{Invoice.Status}"];
    public string Customer => Invoice.Customer ?? Loc.Instance["HistoryWalkIn"];
}

public sealed record PostedReturnRow(PostedReturnItem Document)
{
    public string Date => Document.DateUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
}

public sealed class InvoiceReturnRow(ReturnableInvoiceLine line, bool allowed) : ViewModelBase
{
    private string _quantityText = string.Empty;
    private bool _resalable = true;
    public ReturnableInvoiceLine Line { get; } = line;
    public bool CanEdit => allowed && Line.Remaining > 0m;
    public bool Resalable { get => _resalable; set => SetProperty(ref _resalable, value); }
    public string QuantityText { get => _quantityText; set => SetProperty(ref _quantityText, value); }
    private bool HasValidNumber => string.IsNullOrWhiteSpace(QuantityText)
        || decimal.TryParse(QuantityText, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.CurrentCulture, out _);
    public decimal Quantity => decimal.TryParse(QuantityText, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
        CultureInfo.CurrentCulture, out var value) ? value : 0m;
    public bool IsQuantityValid => HasValidNumber && Quantity >= 0m && Quantity <= Line.Remaining
        && decimal.Round(Quantity, 3) == Quantity && (CanEdit || Quantity == 0m);
}
