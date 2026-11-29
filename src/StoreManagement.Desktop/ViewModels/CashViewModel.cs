using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.Services;
using StoreManagement.Domain.Cash;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Desktop.ViewModels;

public sealed class CashViewModel : ViewModelBase
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly CodeGeneratorService _codeGen;
    private decimal _openingBalance;
    private decimal _closingBalance;
    private bool _hasOpenSession;
    private string _activeSessionSummary = "No active cash session.";
    private string _statusMessage = string.Empty;

    private bool _isExpenseFormOpen;
    private LookupOption? _selectedExpenseCategory;
    private decimal _expenseAmount;
    private string _expenseDescription = string.Empty;

    public CashViewModel(IDbContextFactory<StoreDbContext> dbFactory, CodeGeneratorService codeGen)
    {
        _dbFactory = dbFactory;
        _codeGen = codeGen;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        OpenSessionCommand = new AsyncRelayCommand(OpenSessionAsync, () => !HasOpenSession);
        CloseSessionCommand = new AsyncRelayCommand(CloseSessionAsync, () => HasOpenSession);
        OpenExpenseFormCommand = new RelayCommand(() => { IsExpenseFormOpen = true; ExpenseAmount = 0m; ExpenseDescription = string.Empty; });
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

        var openSession = await db.CashSessions
            .AsNoTracking()
            .Include(x => x.CashRegister)
            .FirstOrDefaultAsync(x => x.Status == CashSessionStatus.Open);

        HasOpenSession = openSession is not null;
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
                s.CashRegister.Name,
                s.OpenedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                s.OpeningBalance,
                s.ClosingBalance,
                s.ClosingVariance,
                s.Status.ToString()));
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
                t.TransactionDateUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                t.TransactionType.ToString(),
                t.Direction.ToString(),
                t.Amount,
                t.Description ?? string.Empty));
        }
    }

    private async Task OpenSessionAsync()
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var register = await db.CashRegisters.FirstAsync(x => x.IsDefault && x.IsActive);
            var session = new CashSession(register.Id, OpeningBalance, openedByUserId: 1);
            db.CashSessions.Add(session);
            await db.SaveChangesAsync();

            StatusMessage = $"Cash session #{session.Id} opened with {OpeningBalance:N2}.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private async Task CloseSessionAsync()
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var session = await db.CashSessions.FirstOrDefaultAsync(x => x.Status == CashSessionStatus.Open);
            if (session is null) return;

            var txs = await db.CashTransactions
                .AsNoTracking()
                .Where(x => x.CashSessionId == session.Id)
                .ToListAsync();

            var netMovements = txs.Sum(x => x.Direction == CashDirection.In ? x.Amount : -x.Amount);
            var expected = session.OpeningBalance + netMovements;

            session.Close(ClosingBalance, expected, closedByUserId: 1);
            await db.SaveChangesAsync();

            StatusMessage = $"Session #{session.Id} closed. Variance: {session.ClosingVariance:N2}.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private async Task SaveExpenseAsync()
    {
        var isAr = Loc.Instance.IsArabic;
        if (SelectedExpenseCategory is null)
        {
            StatusMessage = isAr ? "اختر بند المصروف" : "Select an expense category.";
            return;
        }
        if (ExpenseAmount <= 0)
        {
            StatusMessage = isAr ? "يرجى إدخال قيمة صحيحة" : "Enter a valid expense amount.";
            return;
        }
        if (string.IsNullOrWhiteSpace(ExpenseDescription))
        {
            StatusMessage = isAr ? "يرجى إدخال وصف المصروف" : "Description is required.";
            return;
        }

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var openSession = await db.CashSessions.FirstOrDefaultAsync(x => x.Status == CashSessionStatus.Open);
            var cashMethod = await db.PaymentMethods.AsNoTracking().FirstOrDefaultAsync(x => x.IsActive);
            var expNumber = await _codeGen.NextExpenseNumberAsync();
            var now = DateTime.UtcNow;

            var expense = new Expense(
                expNumber,
                SelectedExpenseCategory.Id,
                ExpenseAmount,
                ExpenseDescription.Trim(),
                now,
                openSession?.Id,
                cashMethod?.Id);
            expense.Post(userId: 1, postedAtUtc: now);
            db.Expenses.Add(expense);
            await db.SaveChangesAsync();

            if (openSession is not null)
            {
                db.CashTransactions.Add(new CashTransaction(
                    openSession.Id,
                    CashTransactionType.Expense,
                    CashDirection.Out,
                    ExpenseAmount,
                    now,
                    referenceType: 5,
                    referenceId: expense.Id,
                    description: $"{expNumber}: {ExpenseDescription.Trim()}"));
                await db.SaveChangesAsync();
            }

            IsExpenseFormOpen = false;
            StatusMessage = isAr
                ? $"✔ تم ترحيل مصروف {ExpenseAmount:N2} ج.م ({expNumber})"
                : $"✔ Expense {expNumber} ({ExpenseAmount:N2}) posted.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }
}

public sealed record CashSessionRow(long Id, string Register, string OpenedAt, decimal Opening, decimal? Closing, decimal? Variance, string Status);
public sealed record CashTransactionRow(string DateDisplay, string Type, string Direction, decimal Amount, string Description);
