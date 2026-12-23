using StoreManagement.Domain.Catalog;
using StoreManagement.Domain.Sales;

namespace StoreManagement.Domain.Cash;

public sealed class ExpenseCategory : Entity
{
    private ExpenseCategory() { }

    public ExpenseCategory(string code, string name, string? nameAr = null)
    {
        Code = Require(code, nameof(code), 30);
        Name = Require(name, nameof(name), 100);
        NameAr = nameAr;
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Value is required.", parameter)
            : value.Trim().Length > maxLength
                ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter)
                : value.Trim();
}

public sealed class Expense
{
    private Expense() { }

    public Expense(
        string expenseNumber,
        long expenseCategoryId,
        decimal amount,
        string description,
        DateTime? expenseDateUtc = null,
        long? cashSessionId = null,
        long? paymentMethodId = null)
    {
        if (expenseCategoryId <= 0) throw new ArgumentOutOfRangeException(nameof(expenseCategoryId));
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));

        ExpenseNumber = Require(expenseNumber, nameof(expenseNumber), 50);
        ExpenseCategoryId = expenseCategoryId;
        Amount = amount;
        Description = Require(description, nameof(description), 300);
        ExpenseDateUtc = expenseDateUtc ?? DateTime.UtcNow;
        CashSessionId = cashSessionId;
        PaymentMethodId = paymentMethodId;
        Status = ExpenseStatus.Draft;
    }

    public long Id { get; private set; }
    public string ExpenseNumber { get; private set; } = null!;
    public long ExpenseCategoryId { get; private set; }
    public ExpenseCategory ExpenseCategory { get; private set; } = null!;
    public long? CashSessionId { get; private set; }
    public CashSession? CashSession { get; private set; }
    public long? PaymentMethodId { get; private set; }
    public PaymentMethod? PaymentMethod { get; private set; }
    public decimal Amount { get; private set; }
    public DateTime ExpenseDateUtc { get; private set; }
    public string Description { get; private set; } = null!;
    public ExpenseStatus Status { get; private set; }
    public DateTime? PostedAtUtc { get; private set; }
    public long? PostedByUserId { get; private set; }
    public DateTime? CancelledAtUtc { get; private set; }
    public long? CancelledByUserId { get; private set; }

    public void Post(long? userId = null, DateTime? postedAtUtc = null)
    {
        if (Status != ExpenseStatus.Draft) throw new InvalidOperationException("Only draft expenses can be posted.");
        Status = ExpenseStatus.Posted;
        PostedByUserId = userId;
        PostedAtUtc = postedAtUtc ?? DateTime.UtcNow;
    }

    public void Cancel(long? userId = null, DateTime? cancelledAtUtc = null)
    {
        if (Status == ExpenseStatus.Cancelled) throw new InvalidOperationException("The expense is already cancelled.");
        Status = ExpenseStatus.Cancelled;
        CancelledByUserId = userId;
        CancelledAtUtc = cancelledAtUtc ?? DateTime.UtcNow;
    }

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Value is required.", parameter)
            : value.Trim().Length > maxLength
                ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter)
                : value.Trim();
}
