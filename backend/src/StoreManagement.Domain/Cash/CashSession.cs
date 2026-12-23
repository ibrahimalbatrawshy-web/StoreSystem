namespace StoreManagement.Domain.Cash;

public sealed class CashSession
{
    private CashSession() { }

    public CashSession(long cashRegisterId, decimal openingBalance, long? openedByUserId = null, DateTime? openedAtUtc = null)
    {
        if (cashRegisterId <= 0) throw new ArgumentOutOfRangeException(nameof(cashRegisterId));
        if (openingBalance < 0) throw new ArgumentOutOfRangeException(nameof(openingBalance));

        CashRegisterId = cashRegisterId;
        OpeningBalance = openingBalance;
        OpenedByUserId = openedByUserId;
        OpenedAtUtc = openedAtUtc ?? DateTime.UtcNow;
        Status = CashSessionStatus.Open;
    }

    public long Id { get; private set; }
    public long CashRegisterId { get; private set; }
    public CashRegister CashRegister { get; private set; } = null!;
    public decimal OpeningBalance { get; private set; }
    public DateTime OpenedAtUtc { get; private set; }
    public long? OpenedByUserId { get; private set; }
    public CashSessionStatus Status { get; private set; }
    public DateTime? ClosedAtUtc { get; private set; }
    public long? ClosedByUserId { get; private set; }
    public decimal? ClosingBalance { get; private set; }
    public decimal? ExpectedClosingBalance { get; private set; }
    public decimal? ClosingVariance { get; private set; }

    public void Close(decimal actualClosingBalance, decimal expectedClosingBalance, long? closedByUserId = null, DateTime? closedAtUtc = null)
    {
        if (Status != CashSessionStatus.Open) throw new InvalidOperationException("Only open cash sessions can be closed.");
        if (actualClosingBalance < 0) throw new ArgumentOutOfRangeException(nameof(actualClosingBalance));

        Status = CashSessionStatus.Closed;
        ClosingBalance = actualClosingBalance;
        ExpectedClosingBalance = expectedClosingBalance;
        ClosingVariance = actualClosingBalance - expectedClosingBalance;
        ClosedByUserId = closedByUserId;
        ClosedAtUtc = closedAtUtc ?? DateTime.UtcNow;
    }
}
