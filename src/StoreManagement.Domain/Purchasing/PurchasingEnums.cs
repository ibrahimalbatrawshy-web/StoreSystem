namespace StoreManagement.Domain.Purchasing;

public enum PurchaseDocumentStatus : short
{
    Draft = 1,
    Posted = 2,
    Cancelled = 3,
    Voided = 4
}

public enum ReturnCondition : short
{
    Resalable = 1,
    Damaged = 2,
    Expired = 3,
    Quarantine = 4,
    SupplierReturn = 5
}

public enum SupplierTransactionType : short
{
    Purchase = 1,
    Payment = 2,
    PurchaseReturn = 3,
    Credit = 4,
    Reversal = 5
}
