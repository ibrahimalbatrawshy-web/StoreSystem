namespace StoreManagement.Domain.Cash;

public enum CashSessionStatus : short
{
    Open = 1,
    Closed = 2
}

public enum CashTransactionType : short
{
    Opening = 1,
    Sale = 2,
    CustomerPayment = 3,
    SupplierPayment = 4,
    Expense = 5,
    Deposit = 6,
    Withdrawal = 7,
    Adjustment = 8
}

public enum CashDirection : short
{
    In = 1,
    Out = 2
}

public enum ExpenseStatus : short
{
    Draft = 1,
    Posted = 2,
    Cancelled = 3
}
