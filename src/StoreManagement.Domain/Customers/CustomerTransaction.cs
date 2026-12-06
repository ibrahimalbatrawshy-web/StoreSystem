using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Customers;

public sealed class CustomerTransaction
{
    private CustomerTransaction() { }
    public CustomerTransaction(long customerId, CustomerTransactionType transactionType, short referenceType, long referenceId, decimal debit, decimal credit, decimal runningBalance, DateTime transactionDateUtc, DateTime? dueDateUtc = null)
    {
        if (customerId <= 0) throw new ArgumentOutOfRangeException(nameof(customerId));
        if (referenceId <= 0) throw new ArgumentOutOfRangeException(nameof(referenceId));
        if (debit < 0 || credit < 0 || debit > 0 && credit > 0 || debit == 0 && credit == 0) throw new ArgumentException("A transaction must contain exactly one positive debit or credit amount.");
        CustomerId = customerId; TransactionType = transactionType; ReferenceType = referenceType; ReferenceId = referenceId; Debit = debit; Credit = credit; RunningBalance = runningBalance; TransactionDateUtc = transactionDateUtc; DueDateUtc = dueDateUtc;
    }
    public long Id { get; private set; }
    public long CustomerId { get; private set; }
    public CustomerTransactionType TransactionType { get; private set; }
    public short ReferenceType { get; private set; }
    public long ReferenceId { get; private set; }
    public DateTime TransactionDateUtc { get; private set; }
    public DateTime? DueDateUtc { get; private set; }
    public decimal Debit { get; private set; }
    public decimal Credit { get; private set; }
    public decimal RunningBalance { get; private set; }
    public long? ReversalOfTransactionId { get; private set; }
}
