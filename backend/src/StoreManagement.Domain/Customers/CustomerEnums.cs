namespace StoreManagement.Domain.Customers;

public enum BillingCycle : short
{
    PerInvoice = 1,
    Monthly = 2,
    Weekly = 3
}

public enum CreditPeriodStatus : short
{
    Open = 1,
    Closed = 2,
    Cancelled = 3
}

public enum CustomerTransactionType : short
{
    Sale = 1,
    Payment = 2,
    SalesReturn = 3,
    Adjustment = 4,
    Reversal = 5
}

public enum CustomerPaymentStatus : short
{
    Completed = 1,
    Voided = 2,
    Reversed = 3
}
