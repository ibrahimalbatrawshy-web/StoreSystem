namespace StoreManagement.Domain;

public sealed record StoreProfile(string Name = "", decimal Rate = 0)
{
    public bool Valid() => Name is {Length: <= 80} && !Name.Any(char.IsControl) &&
        Rate is >= 0 and <= 100 && decimal.Round(Rate,2)==Rate;
    public decimal Included(decimal gross) => decimal.Round(gross*Rate/(100+Rate),2,MidpointRounding.AwayFromZero);
}

public sealed record AccountCarry(string Name, bool Supplier, decimal Balance);
public sealed record PeriodEnd(DateTimeOffset At, decimal SalesToDate, decimal TaxToDate,
    decimal NetSales, decimal Tax, AccountCarry[] Balances)
{
    public static PeriodEnd Close(PeriodEnd? prior, decimal sales, decimal tax, AccountCarry[] accounts) =>
        new(DateTimeOffset.UtcNow,sales,tax,sales-(prior?.SalesToDate??0),tax-(prior?.TaxToDate??0),accounts);
}

public sealed record Restrictions(string Employee, string[] Blocked)
{
    public static readonly string[] Actions = ["sale","return","catalog","purchase","stock","cash","accounts","transfer"];
    public bool Valid() => Blocked is {Length: <= 8} && Blocked.All(Actions.Contains);
}
