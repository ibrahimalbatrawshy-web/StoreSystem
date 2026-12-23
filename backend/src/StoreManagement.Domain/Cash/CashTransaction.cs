namespace StoreManagement.Domain.Cash;

public sealed class CashTransaction
{
    private CashTransaction() { }

    public CashTransaction(
        long cashSessionId,
        CashTransactionType transactionType,
        CashDirection direction,
        decimal amount,
        DateTime? transactionDateUtc = null,
        short? referenceType = null,
        long? referenceId = null,
        string? description = null)
    {
        if (cashSessionId <= 0) throw new ArgumentOutOfRangeException(nameof(cashSessionId));
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));

        CashSessionId = cashSessionId;
        TransactionType = transactionType;
        Direction = direction;
        Amount = amount;
        TransactionDateUtc = transactionDateUtc ?? DateTime.UtcNow;
        ReferenceType = referenceType;
        ReferenceId = referenceId;
        Description = description;
    }

    public long Id { get; private set; }
    public long CashSessionId { get; private set; }
    public CashSession CashSession { get; private set; } = null!;
    public CashTransactionType TransactionType { get; private set; }
    public CashDirection Direction { get; private set; }
    public decimal Amount { get; private set; }
    public DateTime TransactionDateUtc { get; private set; }
    public short? ReferenceType { get; private set; }
    public long? ReferenceId { get; private set; }
    public string? Description { get; private set; }
}
