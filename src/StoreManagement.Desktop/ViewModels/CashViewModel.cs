using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Domain.Cash;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop.ViewModels;

public sealed class CashViewModel : ViewModelBase
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly FinancialPostingService _financialPosting;
    private ExpensePostingRequest? _pendingExpense;
    private long? _openSessionId;
    private CashShiftSummary? _shiftSummary;
    private decimal _openingBalance;
    private decimal _closingBalance;
    private bool _hasOpenSession;
    private string _activeSessionSummary = "No active cash session.";
    private string _statusMessage = string.Empty;

    private bool _isExpenseFormOpen;
    private LookupOption? _selectedExpenseCategory;
    private decimal _expenseAmount;
    private string _expenseDescription = string.Empty;

    public CashViewModel(IDbContextFactory<StoreDbContext> dbFactory, FinancialPostingService financialPosting)
    {
        _dbFactory = dbFactory;
        _financialPosting = financialPosting;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        OpenSessionCommand = new AsyncRelayCommand(OpenSessionAsync, () => !HasOpenSession);
        CloseSessionCommand = new AsyncRelayCommand(CloseSessionAsync, () => HasOpenSession);
        OpenExpenseFormCommand = new RelayCommand(() => { _pendingExpense = null; IsExpenseFormOpen = true; ExpenseAmount = 0m; ExpenseDescription = string.Empty; });
        CancelExpenseFormCommand = new RelayCommand(() => IsExpenseFormOpen = false);
        SaveExpenseCommand = new AsyncRelayCommand(SaveExpenseAsync);
    }

    public decimal OpeningBalance { get => _openingBalance; set => SetProperty(ref _openingBalance, value); }
    public decimal ClosingBalance { get => _closingBalance; set => SetProperty(ref _closingBalance, value); }
    public bool HasOpenSession
    {
        get => _hasOpenSession;
        set
        {
            if (SetProperty(ref _hasOpenSession, value))
                CommandManager.InvalidateRequerySuggested();
        }
    }
    public string ActiveSessionSummary { get => _activeSessionSummary; set => SetProperty(ref _activeSessionSummary, value); }
    public string StatusMessage { get => _statusMessage; set => SetProperty(ref _statusMessage, value); }
    public CashShiftSummary? ShiftSummary
    {
        get => _shiftSummary;
        private set => SetProperty(ref _shiftSummary, value);
    }

    public bool IsExpenseFormOpen { get => _isExpenseFormOpen; set => SetProperty(ref _isExpenseFormOpen, value); }
    public LookupOption? SelectedExpenseCategory { get => _selectedExpenseCategory; set => SetProperty(ref _selectedExpenseCategory, value); }
    public decimal ExpenseAmount { get => _expenseAmount; set => SetProperty(ref _expenseAmount, value); }
    public string ExpenseDescription { get => _expenseDescription; set => SetProperty(ref _expenseDescription, value); }

    public ObservableCollection<CashSessionRow> Sessions { get; } = [];
    public ObservableCollection<CashTransactionRow> Transactions { get; } = [];
    public ObservableCollection<LookupOption> ExpenseCategories { get; } = [];

    public ICommand RefreshCommand { get; }
    public ICommand OpenSessionCommand { get; }
    public ICommand CloseSessionCommand { get; }
    public ICommand OpenExpenseFormCommand { get; }
    public ICommand CancelExpenseFormCommand { get; }
    public ICommand SaveExpenseCommand { get; }

    public async Task LoadAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var isAr = Loc.Instance.IsArabic;

        var categories = await db.ExpenseCategories
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new LookupOption(x.Id, isAr ? (x.NameAr ?? x.Name) : x.Name))
            .ToListAsync();
        ExpenseCategories.Clear();
        foreach (var c in categories) ExpenseCategories.Add(c);
        SelectedExpenseCategory ??= ExpenseCategories.FirstOrDefault();

        var openSession = await CashDrawer.OpenSessions(db)
            .AsNoTracking()
            .Include(x => x.CashRegister)
            .SingleOrDefaultAsync();

        _openSessionId = openSession?.Id;
        HasOpenSession = openSession is not null;
        ShiftSummary = null;
        if (openSession is not null)
        {
            var totals = await CashDrawer.ShiftMovements(db, openSession.Id)
                .GroupBy(t => t.Direction)
                .Select(g => new { Direction = g.Key, Amount = g.Sum(t => t.Amount) })
                .ToListAsync();
            var incoming = totals.SingleOrDefault(t => t.Direction == CashDirection.In)?.Amount ?? 0m;
            var outgoing = totals.SingleOrDefault(t => t.Direction == CashDirection.Out)?.Amount ?? 0m;
            ShiftSummary = new CashShiftSummary(openSession.OpeningBalance, incoming, outgoing,
                openSession.OpeningBalance + incoming - outgoing);
        }
        ActiveSessionSummary = openSession is null
            ? (isAr ? "مفيش شيفت مفتوح حالياً. افتح شيفت عشان تتابع حركة الدرج." : "No active cash session. Open a shift to track drawer cash.")
            : $"{(isAr ? openSession.CashRegister.NameAr ?? openSession.CashRegister.Name : openSession.CashRegister.Name)} • {(isAr ? "مفتوح من" : "Opened")} {openSession.OpenedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm} • {(isAr ? "بداية" : "Opening")}: {openSession.OpeningBalance:N2}";

        var sessions = await db.CashSessions
            .AsNoTracking()
            .Include(x => x.CashRegister)
            .OrderByDescending(x => x.Id)
            .Take(20)
            .ToListAsync();

        Sessions.Clear();
        foreach (var s in sessions)
        {
            Sessions.Add(new CashSessionRow(
                s.Id,
                isAr ? s.CashRegister.NameAr ?? s.CashRegister.Name : s.CashRegister.Name,
                s.OpenedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                s.OpeningBalance,
                s.ExpectedClosingBalance,
                s.ClosingBalance,
                s.ClosingVariance,
                Loc.Instance[$"Shift{s.Status}"]));
        }

        var txs = await db.CashTransactions
            .AsNoTracking()
            .OrderByDescending(x => x.Id)
            .Take(30)
            .ToListAsync();

        Transactions.Clear();
        foreach (var t in txs)
        {
            Transactions.Add(new CashTransactionRow(
                t.CashSessionId,
                t.TransactionDateUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                Loc.Instance[t.ReferenceType == SalesHistoryService.CashReturnReferenceType ? "MovementSalesReturn" : $"Movement{t.TransactionType}"],
                Loc.Instance[$"Cash{t.Direction}"],
                t.Amount,
                t.Description ?? string.Empty));
        }
    }


    private async Task OpenSessionAsync()
    {
        var amount = OpeningBalance;
        try
        {
            var id = await _financialPosting.OpenSessionAsync(amount);
            StatusMessage = $"Cash session #{id} opened with {amount:N2}.";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }

        await RefreshAfterPostingAsync();
    }


    private async Task CloseSessionAsync()
    {
        if (_openSessionId is not long sessionId) return;
        try
        {
            var variance = await _financialPosting.CloseSessionAsync(sessionId, ClosingBalance);
            StatusMessage = $"Session #{sessionId} closed. Variance: {variance:N2}.";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }

        await RefreshAfterPostingAsync();
    }


    private async Task SaveExpenseAsync()
    {
        if (!IsExpenseFormOpen || SelectedExpenseCategory is not { } category) return;

        var amount = ExpenseAmount;
        var request = new ExpensePostingRequest(category.Id, amount, ExpenseDescription.Trim(), _pendingExpense?.OperationId ?? Guid.NewGuid());
        if (_pendingExpense is not null && _pendingExpense != request)
            request = request with { OperationId = Guid.NewGuid() };
        _pendingExpense = request;

        string number;
        try
        {
            number = await _financialPosting.PostExpenseAsync(request);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            return;
        }

        _pendingExpense = null;
        IsExpenseFormOpen = false;
        StatusMessage = Loc.Instance.IsArabic
            ? $"تم ترحيل مصروف {amount:N2} ج.م ({number})"
            : $"Expense {number} ({amount:N2}) posted.";
        await RefreshAfterPostingAsync();
    }

    private async Task RefreshAfterPostingAsync()
    {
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

public sealed record CashShiftSummary(decimal Opening, decimal Incoming, decimal Outgoing, decimal Expected);
public sealed record CashSessionRow(long Id, string Register, string OpenedAt, decimal Opening, decimal? Expected, decimal? Closing, decimal? Variance, string Status);
public sealed record CashTransactionRow(long SessionId, string DateDisplay, string Type, string Direction, decimal Amount, string Description);
