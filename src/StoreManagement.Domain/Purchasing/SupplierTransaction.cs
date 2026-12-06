using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Purchasing;

public sealed class SupplierTransaction
{
    private SupplierTransaction() { }
    public SupplierTransaction(long supplierId, SupplierTransactionType transactionType, short documentType, long documentId, decimal debit, decimal credit, decimal runningBalance, DateTime transactionDateUtc, DateTime? dueDateUtc = null)
    {
        if (supplierId <= 0) throw new ArgumentOutOfRangeException(nameof(supplierId));
        if (documentId <= 0) throw new ArgumentOutOfRangeException(nameof(documentId));
        if (debit < 0 || credit < 0 || debit > 0 && credit > 0) throw new ArgumentException("A transaction must contain either debit or credit.");
        SupplierId = supplierId; TransactionType = transactionType; DocumentType = documentType; DocumentId = documentId; Debit = debit; Credit = credit; RunningBalance = runningBalance; TransactionDateUtc = transactionDateUtc; DueDateUtc = dueDateUtc;
    }
    public long Id { get; private set; }
    public long SupplierId { get; private set; }
    public SupplierTransactionType TransactionType { get; private set; }
    public short DocumentType { get; private set; }
    public long DocumentId { get; private set; }
    public decimal Debit { get; private set; }
    public decimal Credit { get; private set; }
    public decimal RunningBalance { get; private set; }
    public DateTime? DueDateUtc { get; private set; }
    public DateTime TransactionDateUtc { get; private set; }
    public long? ReversalOfTransactionId { get; private set; }
}
