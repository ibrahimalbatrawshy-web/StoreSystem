using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Customers;

public sealed class CreditPeriod : Entity
{
    private CreditPeriod() { }
    public CreditPeriod(long customerId, DateTime startDate, DateTime endDate, DateTime dueDate, decimal openingBalance = 0)
    {
        if (customerId <= 0) throw new ArgumentOutOfRangeException(nameof(customerId));
        if (endDate.Date < startDate.Date) throw new ArgumentException("The period end must be on or after the start.", nameof(endDate));
        if (dueDate.Date < startDate.Date) throw new ArgumentException("The due date cannot precede the period start.", nameof(dueDate));
        if (openingBalance < 0) throw new ArgumentOutOfRangeException(nameof(openingBalance));
        CustomerId = customerId; StartDate = startDate.Date; EndDate = endDate.Date; DueDate = dueDate.Date; OpeningBalance = openingBalance; Status = CreditPeriodStatus.Open;
    }
    public long CustomerId { get; private set; }
    public DateTime StartDate { get; private set; }
    public DateTime EndDate { get; private set; }
    public DateTime DueDate { get; private set; }
    public decimal OpeningBalance { get; private set; }
    public decimal Charges { get; private set; }
    public decimal Payments { get; private set; }
    public decimal Credits { get; private set; }
    public decimal ClosingBalance => OpeningBalance + Charges - Payments - Credits;
    public CreditPeriodStatus Status { get; private set; }
    public void AddCharge(decimal amount) { EnsureOpen(); if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount)); Charges += amount; }
    public void AddPayment(decimal amount) { EnsureOpen(); if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount)); Payments += amount; }
    public void AddCredit(decimal amount) { EnsureOpen(); if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount)); Credits += amount; }
    public CreditPeriod Close() { EnsureOpen(); Status = CreditPeriodStatus.Closed; return this; }
    public CreditPeriod Rollover(DateTime nextStart, DateTime nextEnd, DateTime nextDue) { if (Status != CreditPeriodStatus.Closed) throw new InvalidOperationException("Only a closed period can roll over."); return new CreditPeriod(CustomerId, nextStart, nextEnd, nextDue, ClosingBalance); }
    private void EnsureOpen() { if (Status != CreditPeriodStatus.Open) throw new InvalidOperationException("The credit period is not open."); }
}
