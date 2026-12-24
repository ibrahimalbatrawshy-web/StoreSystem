namespace StoreManagement.Application;

public record PurchaseInput(string Sku, decimal Quantity, decimal Cost, int Pack = 1, string? Batch = null, DateOnly? Expiry = null);
public record PurchaseCommand(Guid Version, int SupplierId, string Reference, PurchaseInput[] Lines,
    decimal Paid = 0, DateOnly? Due = null);
public record PurchaseLine(string Sku, string Name, string Unit, decimal Quantity, decimal Cost,
    int Pack = 1, string? Batch = null, DateOnly? Expiry = null, decimal? Remaining = null);
public record Purchase(int SupplierId, string Reference, DateTimeOffset CreatedAt,
    PurchaseLine[] Lines, decimal Total, decimal Paid, DateOnly? Due);

public sealed partial class DemoStore
{
    public Snapshot? Receive(PurchaseCommand command)
    {
        lock (gate)
        {
            var reference = command.Reference?.Trim();
            if (command.Version != state.Version || command.Lines is not { Length: > 0 and <= 100 }
                || string.IsNullOrEmpty(reference) || reference.Length > 60 || reference.Any(char.IsControl)
                || command.Paid < 0 || decimal.Round(command.Paid, 2) != command.Paid) return null;

            var supplier = state.Accounts.FirstOrDefault(a => a.Id == command.SupplierId && a.Kind == "supplier");
            if (supplier is null || supplier.Entries.Any(e =>
                e.Reference.Equals(reference, StringComparison.OrdinalIgnoreCase))) return null;

            var stock = state.Items.ToDictionary(i => i.Sku);
            var seen = new HashSet<string>();
            var lines = new List<PurchaseLine>();
            decimal total = 0;
            foreach (var line in command.Lines)
            {
                if (line is null || string.IsNullOrEmpty(line.Sku) || !seen.Add(line.Sku)
                    || !stock.TryGetValue(line.Sku, out var item) || item.Archived
                    || !Domain.Trading.Valid(line.Quantity,item.Unit=="KG"?3:0) || line.Cost is <= 0 or > 1000000
                    || decimal.Round(line.Cost, 2) != line.Cost) return null;

                var value=Domain.Trading.Money(line.Quantity*line.Cost);
                if(value<=0) return null;
                total += value;
                var batch = line.Batch?.Trim();
                if (line.Pack is < 1 or > 10000 || (line.Pack > 1 && item.Unit != "PCS") ||
                    line.Quantity * (long)line.Pack > 1000000 || batch?.Length > 50 ||
                    batch?.Any(char.IsControl) == true || line.Expiry < StoreDay) return null;
                var units = line.Quantity * line.Pack;
                var unitCost = decimal.Round(line.Cost / line.Pack, 2, MidpointRounding.AwayFromZero);
                if (unitCost <= 0) return null;
                lines.Add(new(item.Sku, item.Name, item.Unit, line.Quantity, line.Cost, line.Pack,
                    string.IsNullOrEmpty(batch) ? null : batch, line.Expiry, units));
                stock[item.Sku] = item with { Stock = item.Stock + units, LastCost = unitCost };
            }
            if (total > 999999999.99m || command.Paid > total ||
                (command.Paid == total && command.Due.HasValue)) return null;

            var purchase = new Purchase(supplier.Id, reference, DateTimeOffset.UtcNow,
                lines.ToArray(), total, command.Paid, command.Due);
            CreditEntry[] entries = [.. supplier.Entries, new("purchase", reference, total, command.Due, null)];
            if (command.Paid > 0)
                entries = [.. entries, new("payment", reference, -command.Paid, null, null)];
            return CommitCash(state with
            {
                Version = Guid.NewGuid(),
                Items = stock.Values.ToArray(),
                Purchases = [.. state.Purchases, purchase],
                Accounts = state.Accounts.Select(a => a.Id == supplier.Id ? a with { Entries = entries } : a).ToArray()
            }, "purchase", -command.Paid, $"{supplier.Name} • {reference}");
        }
    }
}
