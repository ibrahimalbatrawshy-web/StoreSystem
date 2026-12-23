namespace StoreManagement.Application;

public record AccountCommand(Guid Version, string Action, string? Name = null, string? Kind = null,
    int AccountId = 0, string? Reference = null, decimal Amount = 0, DateOnly? Due = null,
    decimal? CreditLimit = null);

public sealed class CreditLimitExceededException : Exception;
public record LimitChange(decimal? Previous, decimal? Current, DateTimeOffset At);

public record CreditEntry(string Type, string Reference, decimal Amount, DateOnly? Due, int? InvoiceNumber)
{
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}

public record CreditAccount(int Id, string Name, string Kind, CreditEntry[] Entries)
{
    public decimal? CreditLimit { get; init; }
    public LimitChange[] LimitChanges { get; init; } = [];
    public decimal Balance => Entries.Sum(e => e.Amount);
}

public sealed partial class DemoStore
{
    private CreditAccount[] Append(CreditAccount account, CreditEntry entry) =>
        state.Accounts.Select(a => a.Id == account.Id
            ? a with { Entries = [.. a.Entries, entry] } : a).ToArray();

    public Snapshot? UpdateAccount(AccountCommand command)
    {
        lock (gate)
        {
            if (command.Version != state.Version) return null;
            if (command.Action == "create")
            {
                var name = command.Name?.Trim();
                if (string.IsNullOrEmpty(name) || name.Length > 80 ||
                    command.Kind is not ("customer" or "company" or "supplier") ||
                    state.Accounts.Any(a => a.Kind == command.Kind &&
                        a.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return null;
                var added = new CreditAccount(state.Accounts.Length + 1, name, command.Kind, []);
                return state = state with { Version = Guid.NewGuid(), Accounts = [.. state.Accounts, added] };
            }

            var account = state.Accounts.FirstOrDefault(a => a.Id == command.AccountId);
            if (command.Action is "setLimit" or "removeLimit")
            {
                var limit = command.CreditLimit;
                if (account is null || account.Kind == "supplier" || account.CreditLimit == limit ||
                    (command.Action == "setLimit") != limit.HasValue ||
                    limit is decimal value && (value is < 0 or > 999999999.99m || decimal.Round(value, 2) != value))
                    return null;
                var change = new LimitChange(account.CreditLimit, limit, DateTimeOffset.UtcNow);
                var updated = account with { CreditLimit = limit, LimitChanges = [.. account.LimitChanges, change] };
                return state = state with { Version = Guid.NewGuid(),
                    Accounts = state.Accounts.Select(a => a.Id == account.Id ? updated : a).ToArray() };
            }
            var reference = command.Reference?.Trim();
            var amount = command.Amount;
            if (account is null || string.IsNullOrEmpty(reference) || reference.Length > 60 ||
                amount is <= 0 or > 999999999.99m || decimal.Round(amount, 2) != amount) return null;

            var invoices = state.Invoices;
            CreditEntry entry;
            if (command.Action == "debt" && account.Kind == "supplier")
            {
                if (account.Entries.Any(e => e.Reference.Equals(reference, StringComparison.OrdinalIgnoreCase)))
                    return null;
                entry = new("debt", reference, amount, command.Due, null);
            }
            else if (command.Action == "payment")
            {
                var history = account.Entries.Where(e => e.Reference == reference).ToArray();
                if (amount > history.Sum(e => e.Amount)) return null;
                var number = history[0].InvoiceNumber;
                if (number is int n)
                {
                    invoices = state.Invoices.ToArray();
                    var index = Array.FindIndex(invoices, i => i.Number == n);
                    if (index < 0) return null;
                    var sale = invoices[index];
                    invoices[index] = sale with { Outstanding = sale.Outstanding - amount };
                }
                entry = new("payment", reference, -amount, null, number);
            }
            else return null;

            var next = state with { Version = Guid.NewGuid(), Invoices = invoices, Accounts = Append(account, entry) };
            if (command.Action != "payment") return state = next;
            var supplier = account.Kind == "supplier";
            return CommitCash(next, supplier ? "supplier" : "collection", supplier ? -amount : amount,
                $"{account.Name} • {reference}");
        }
    }
}
