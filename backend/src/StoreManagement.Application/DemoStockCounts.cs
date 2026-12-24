namespace StoreManagement.Application;

public record CountInput(string Sku, decimal? Counted);
public record StockCountCommand(Guid Version, string Reason, CountInput[] Lines);
public record CountLine(string Sku, string Name, string Unit, decimal Before, decimal Counted);
public record StockCount(int Number, DateTimeOffset At, string Reason, CountLine[] Lines);

public sealed partial class DemoStore
{
    public Snapshot? CountStock(StockCountCommand command)
    {
        lock (gate)
        {
            var reason = command.Reason?.Trim();
            if (state.Version != command.Version || reason is not { Length: > 0 and <= 160 }
                || reason.Any(char.IsControl) || command.Lines is not { Length: > 0 and <= 100 })
                return null;

            var catalog = state.Items.ToDictionary(i => i.Sku);
            var counted = new Dictionary<string, CountLine>();
            foreach (var input in command.Lines)
            {
                if (input is null || string.IsNullOrEmpty(input.Sku)
                    || !catalog.TryGetValue(input.Sku, out var item) || item.Archived
                    || input.Counted is not decimal quantity || quantity < 0 || quantity > 1000000
                    || decimal.Round(quantity, item.Unit == "KG" ? 3 : 0) != quantity
                    || !counted.TryAdd(item.Sku, new(item.Sku, item.Name, item.Unit, item.Stock, quantity)))
                    return null;
            }

            // Only counted items change. The original document remains immutable after future edits.
            var lots = state.Purchases.ToArray();
            foreach (var row in counted.Values.Where(r => r.Before > r.Counted))
                if (!Consume(lots, catalog[row.Sku], row.Before - row.Counted, false)) return null;
            var document = new StockCount(state.StockCounts.Length + 1, DateTimeOffset.UtcNow, reason, counted.Values.ToArray());
            return state = state with
            {
                Version = Guid.NewGuid(),
                Items = state.Items.Select(i => counted.TryGetValue(i.Sku, out var row)
                    ? i with { Stock = row.Counted } : i).ToArray(),
                Purchases = lots, StockCounts = [.. state.StockCounts, document]
            };
        }
    }
}
