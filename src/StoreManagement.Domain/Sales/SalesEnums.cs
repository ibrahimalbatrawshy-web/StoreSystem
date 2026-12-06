namespace StoreManagement.Domain.Sales;

public enum SalesDocumentStatus : short
{
    Draft = 1,
    Posted = 2,
    Cancelled = 3,
    Voided = 4,
    Returned = 5
}

public enum PaymentMethodType : short
{
    Cash = 1,
    Card = 2,
    BankTransfer = 3,
    CustomerCredit = 4,
    MobileWallet = 5
}

public enum PaymentType : short
{
    Sale = 1,
    CustomerPayment = 2,
    SupplierPayment = 3,
    Refund = 4
}

public enum PaymentStatus : short
{
    Completed = 1,
    Voided = 2,
    Reversed = 3
}

public enum SalesReturnCondition : short
{
    Resalable = 1,
    Damaged = 2,
    Expired = 3,
    Quarantine = 4
}
