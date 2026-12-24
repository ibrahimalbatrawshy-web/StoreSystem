using StoreManagement.Persistence.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Domain.Sales;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Persistence.Application.Services;

public sealed record AccountPaymentRequest(long AccountId, long PaymentMethodId, decimal Amount, Guid OperationId);
public sealed record ExpensePostingRequest(long CategoryId, decimal Amount, string Description, Guid OperationId);

public sealed class FinancialPostingService(IDbContextFactory<StoreDbContext> dbFactory, IAuthorizationService _auth)
{
    public async Task<string> CollectCustomerPaymentAsync(AccountPaymentRequest request, CancellationToken ct = default)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(CollectCustomerPaymentAsync));
        ValidateAmount(request.Amount);
        var number = DocumentNumber("RCP", request.OperationId);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var transaction = await CashDrawer.BeginPostingAsync(db, ct);
        var existing = await db.CustomerPayments.AsNoTracking().SingleOrDefaultAsync(p => p.PaymentNumber == number, ct);
        if (existing is not null)
        {
            CheckReplay(existing.CustomerId == request.AccountId && existing.PaymentMethodId == request.PaymentMethodId
                && existing.Amount == request.Amount);
            return number;
        }

        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == request.AccountId && !c.IsWalkIn && c.IsActive, ct)
            ?? throw new InvalidOperationException("Select an active registered customer.");
        var method = await GetPaymentMethodAsync(db, request.PaymentMethodId, ct);
        var sessionId = await GetDrawerSessionIdAsync(db, method, ct);
        var now = DateTime.UtcNow;
        var balance = customer.OpeningBalance + (await db.CustomerTransactions
            .Where(t => t.CustomerId == customer.Id)
            .SumAsync(t => (decimal?)(t.Debit - t.Credit), ct) ?? 0m);
        var payment = new CustomerPayment(number, customer.Id, method, request.Amount, now, sessionId);
        var invoices = await db.SalesInvoices
            .Where(i => i.CustomerId == customer.Id && i.Status == SalesDocumentStatus.Posted && i.GrandTotal > i.PaidTotal)
            .OrderBy(i => i.InvoiceDateUtc).ThenBy(i => i.Id)
            .ToListAsync(ct);
        var returned = await db.SalesReturns.Where(r => r.CustomerId == customer.Id &&
                r.Status == SalesDocumentStatus.Posted && r.OriginalSalesInvoiceId.HasValue)
            .GroupBy(r => r.OriginalSalesInvoiceId!.Value)
            .Select(g => new { Id = g.Key, Total = g.Sum(r => r.GrandTotal) }).ToDictionaryAsync(r => r.Id, r => r.Total, ct);
        foreach (var invoice in invoices)
        {
            if (payment.UnallocatedAmount == 0m) break;
            var amount = Math.Min(payment.UnallocatedAmount, invoice.BalanceDue - returned.GetValueOrDefault(invoice.Id));
            if (amount <= 0m) continue;
            payment.Allocate(invoice.Id, amount);
            invoice.AddPayment(amount);
        }

        db.CustomerPayments.Add(payment);
        db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "CustomerPayment", number, _auth.CurrentUserId));
        await db.SaveChangesAsync(ct);
        db.CustomerTransactions.Add(new CustomerTransaction(customer.Id, CustomerTransactionType.Payment,
            referenceType: 3, referenceId: payment.Id, debit: 0m, credit: payment.Amount,
            runningBalance: balance - payment.Amount, transactionDateUtc: now));
        AddDrawerMovement(db, sessionId, CashTransactionType.CustomerPayment, CashDirection.In,
            payment.Amount, payment.Id, number, now);
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return number;
    }

    public async Task<string> PaySupplierAsync(AccountPaymentRequest request, CancellationToken ct = default)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(PaySupplierAsync));
        ValidateAmount(request.Amount);
        var number = DocumentNumber("PAY", request.OperationId);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var transaction = await CashDrawer.BeginPostingAsync(db, ct);
        var existing = await db.SupplierPayments.AsNoTracking().SingleOrDefaultAsync(p => p.PaymentNumber == number, ct);
        if (existing is not null)
        {
            CheckReplay(existing.SupplierId == request.AccountId && existing.PaymentMethodId == request.PaymentMethodId
                && existing.Amount == request.Amount);
            return number;
        }

        var supplier = await db.Suppliers.SingleOrDefaultAsync(s => s.Id == request.AccountId && s.IsActive, ct)
            ?? throw new InvalidOperationException("Select an active supplier.");
        var method = await GetPaymentMethodAsync(db, request.PaymentMethodId, ct);
        var sessionId = await GetDrawerSessionIdAsync(db, method, ct);
        var now = DateTime.UtcNow;
        var balance = await PhaseOneWorkflow.GetSupplierBalanceAsync(db, supplier.Id, ct);
        var payment = new SupplierPayment(number, supplier.Id, method, request.Amount, now, sessionId);
        var due = await db.SupplierDues().Where(i => i.SupplierId == supplier.Id && i.GrandTotal > i.PaidTotal)
            .ToDictionaryAsync(i => i.Id, i => i.GrandTotal - i.PaidTotal, ct);
        var invoices = await db.PurchaseInvoices
            .Where(i => i.SupplierId == supplier.Id && i.Status == PurchaseDocumentStatus.Posted && i.GrandTotal > i.PaidTotal)
            .OrderBy(i => i.InvoiceDateUtc).ThenBy(i => i.Id)
            .ToListAsync(ct);
        foreach (var invoice in invoices)
        {
            if (!due.TryGetValue(invoice.Id, out var remaining)) continue;
            var amount = Math.Min(payment.UnallocatedAmount, remaining);
            if (amount == 0m) break;
            payment.Allocate(invoice.Id, amount);
            invoice.RegisterPayment(amount);
        }

        db.SupplierPayments.Add(payment);
        db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "SupplierPayment", number, _auth.CurrentUserId));
        await db.SaveChangesAsync(ct);
        db.SupplierTransactions.Add(new SupplierTransaction(supplier.Id, SupplierTransactionType.Payment,
            documentType: 2, documentId: payment.Id, debit: payment.Amount, credit: 0m,
            runningBalance: balance - payment.Amount, transactionDateUtc: now));
        AddDrawerMovement(db, sessionId, CashTransactionType.SupplierPayment, CashDirection.Out,
            payment.Amount, payment.Id, number, now);
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return number;
    }

    public async Task<string> PostExpenseAsync(ExpensePostingRequest request, CancellationToken ct = default)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(PostExpenseAsync));
        ValidateAmount(request.Amount);
        var description = request.Description.Trim();
        var number = DocumentNumber("EXP", request.OperationId);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var transaction = await CashDrawer.BeginPostingAsync(db, ct);
        var existing = await db.Expenses.AsNoTracking().SingleOrDefaultAsync(e => e.ExpenseNumber == number, ct);
        if (existing is not null)
        {
            CheckReplay(existing.ExpenseCategoryId == request.CategoryId && existing.Amount == request.Amount
                && existing.Description == description);
            return number;
        }

        if (!await db.ExpenseCategories.AnyAsync(c => c.Id == request.CategoryId && c.IsActive, ct))
            throw new InvalidOperationException("Select an active expense category.");
        var method = await db.PaymentMethods
            .Where(m => m.IsActive && m.MethodType == PaymentMethodType.Cash && m.AffectsCashDrawer)
            .OrderByDescending(m => m.Code == "CASH").ThenBy(m => m.Id).FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("Configure an active cash payment method for the drawer.");
        var sessionId = await GetDrawerSessionIdAsync(db, method, ct);
        var now = DateTime.UtcNow;
        var expense = new Expense(number, request.CategoryId, request.Amount, description, now, sessionId, method.Id);
        expense.Post(postedAtUtc: now);
        db.Expenses.Add(expense);
        db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "Expense", number, _auth.CurrentUserId));
        await db.SaveChangesAsync(ct);
        var drawerDescription = $"{number}: {description}";
        AddDrawerMovement(db, sessionId, CashTransactionType.Expense, CashDirection.Out, expense.Amount, expense.Id,
            drawerDescription[..Math.Min(drawerDescription.Length, 300)], now);
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return number;
    }

    public async Task<long> OpenSessionAsync(decimal openingBalance, CancellationToken ct = default)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(OpenSessionAsync));
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var transaction = await CashDrawer.BeginPostingAsync(db, ct);
        var register = await db.CashRegisters.SingleOrDefaultAsync(r => r.IsDefault && r.IsActive, ct)
            ?? throw new InvalidOperationException("Configure an active default cash register.");
        if (await CashDrawer.OpenSessions(db).AnyAsync(ct))
            throw new InvalidOperationException("The default register already has an open shift.");
        var session = new CashSession(register.Id, openingBalance, _auth.CurrentUserId);
        db.CashSessions.Add(session);
        db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "OpenShift", register.Id.ToString(), _auth.CurrentUserId));
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return session.Id;
    }

    public async Task<decimal> CloseSessionAsync(long sessionId, decimal closingBalance, CancellationToken ct = default)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(CloseSessionAsync));
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var transaction = await CashDrawer.BeginPostingAsync(db, ct);
        var session = await CashDrawer.OpenSessions(db).SingleOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new InvalidOperationException("This shift is no longer open on the default register. Refresh before closing.");
        var movements = await CashDrawer.ShiftMovements(db, session.Id)
            .SumAsync(t => (decimal?)(t.Direction == CashDirection.In ? t.Amount : -t.Amount), ct) ?? 0m;
        session.Close(closingBalance, session.OpeningBalance + movements, _auth.CurrentUserId);
        db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "CloseShift", session.Id.ToString(), _auth.CurrentUserId));
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return session.ClosingVariance!.Value;
    }

    private static async Task<PaymentMethod> GetPaymentMethodAsync(StoreDbContext db, long id, CancellationToken ct) =>
        await db.PaymentMethods.SingleOrDefaultAsync(m => m.Id == id && m.IsActive
            && m.MethodType != PaymentMethodType.CustomerCredit, ct)
        ?? throw new InvalidOperationException("Select an active settlement payment method.");

    private static async Task<long?> GetDrawerSessionIdAsync(StoreDbContext db, PaymentMethod method, CancellationToken ct) =>
        method.AffectsCashDrawer
            ? await CashDrawer.OpenSessions(db).Select(s => (long?)s.Id).SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Open a shift on the default cash register before posting a cash movement.")
            : null;

    private static void AddDrawerMovement(StoreDbContext db, long? sessionId, CashTransactionType type,
        CashDirection direction, decimal amount, long referenceId, string description, DateTime now)
    {
        if (sessionId is long id)
            db.CashTransactions.Add(new CashTransaction(id, type, direction, amount, now, (short)type, referenceId, description));
    }

    private static void ValidateAmount(decimal amount)
    {
        if (amount <= 0m || decimal.Round(amount, 2) != amount)
            throw new ArgumentException("Enter a positive amount with at most two decimal places.", nameof(amount));
    }

    private static string DocumentNumber(string prefix, Guid operationId)
    {
        if (operationId == Guid.Empty) throw new ArgumentException("An operation ID is required.", nameof(operationId));
        return $"{prefix}-{operationId:N}";
    }

    private static void CheckReplay(bool matches)
    {
        if (!matches) throw new InvalidOperationException("This operation ID already belongs to a different document.");
    }
}
