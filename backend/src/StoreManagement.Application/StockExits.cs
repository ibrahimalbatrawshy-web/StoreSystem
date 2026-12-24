namespace StoreManagement.Application;

public record ExitCommand(Guid Version, string ExitKind, string Sku, decimal Quantity, int? PurchaseNumber = null, string? Note = null);
public record StockExit(int Number, DateTimeOffset At, string ExitKind, string Sku, decimal Quantity,
    decimal Value, int? PurchaseNumber, string? Note, decimal Cash);

public sealed partial class DemoStore
{
    private static DateOnly StoreDay => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
        DateTime.UtcNow, "Egypt Standard Time"));

    // Copy only changed receipts. Unlabelled stock (opening, positive counts, customer returns)
    // has no asserted expiry. Never assign it a made-up batch number.
    private static void Take(Purchase[] lots, int index, PurchaseLine line, decimal quantity)
    {
        lots[index] = lots[index] with { Lines = lots[index].Lines.Select(l => l == line ?
            l with { Remaining = l.Remaining - quantity } : l).ToArray() };
    }

    private static bool Consume(Purchase[] lots, Item item, decimal quantity, bool sale, List<LotUse>? used = null)
    {
        var day = StoreDay;
        var received = lots.SelectMany((p,i) => p.Lines.Where(l => l.Sku == item.Sku && l.Remaining > 0)
            .Select(l => (i,l))).OrderBy(x => x.l.Expiry ?? DateOnly.MaxValue).ToArray();
        var unknown = item.Stock - received.Sum(x => x.l.Remaining!.Value);
        foreach (var (index,line) in received)
        {
            if (sale && line.Expiry < day) continue;
            var part = Math.Min(quantity, line.Remaining!.Value);
            Take(lots, index, line, part);
            used?.Add(new(index, part));
            quantity -= part;
            if (quantity == 0) break;
        }
        return quantity <= unknown;
    }

    public Snapshot? Exit(ExitCommand command)
    {
        lock (gate)
        {
            var item = state.Items.SingleOrDefault(i => i.Sku == command.Sku);
            var qty = command.Quantity;
            var note = command.Note?.Trim();
            if (state.Version != command.Version || item == null || qty <= 0 || qty > item.Stock ||
                decimal.Round(qty, item.Unit == "KG" ? 3 : 0) != qty || note?.Length > 120 ||
                note?.Any(char.IsControl) == true) return null;
            var lots = state.Purchases.ToArray();
            var accounts = state.Accounts;
            decimal? refundValue=null;
            decimal cash = 0;
            var cost = item.LastCost ?? item.OpeningCost;
            var reference = item.Sku;
            var refund = command.ExitKind == "supplier";
            if (!refund && command.ExitKind is not ("damage" or "expiry" or "loss")) return null;
            if (command.PurchaseNumber is int id)
            {
                if (id < 1 || id > lots.Length) return null;
                var purchase = lots[id-1];
                var line = purchase.Lines.SingleOrDefault(l => l.Sku == item.Sku);
                if (line == null) return null;
                if (line.Remaining.HasValue)
                {
                    if (qty > line.Remaining) return null;
                    Take(lots, id-1, line, qty);
                }
                else
                {
                    var used = state.Exits.Where(e => e.PurchaseNumber == id && e.Sku == item.Sku).Sum(e => e.Quantity);
                    if (qty + used > line.Quantity || !Untracked()) return null;
                }
                cost = line.Cost / line.Pack;
                if (refund)
                {
                    // Return full purchasing units so that the refund is exact even for cartons.
                    if (item.Unit!="KG" && qty % line.Pack != 0) return null;
                    var supplier = accounts.Single(a => a.Id == purchase.SupplierId);
                    reference = supplier.Name + " • " + purchase.Reference;
                    var owed = supplier.Entries.Where(e => e.Reference == purchase.Reference).Sum(e => e.Amount);
                    var previous=state.Exits.Where(e=>e.ExitKind=="supplier" && e.PurchaseNumber==id && e.Sku==item.Sku).Sum(e=>e.Quantity);
                    var total=Domain.Trading.Money((previous+qty)*line.Cost/line.Pack)-Domain.Trading.Money(previous*line.Cost/line.Pack);
                    if(total<=0) return null;
                    refundValue=total;
                    var credit = Math.Min(owed, total);
                    cash = total - credit;
                    if (credit > 0) accounts = Append(supplier, new("return", purchase.Reference, -credit, null, null));
                }
            }
            else if (refund || !Untracked()) return null;

            bool Untracked() => qty <= item.Stock - lots.SelectMany(p => p.Lines)
                .Where(l => l.Sku == item.Sku).Sum(l => l.Remaining ?? 0);
            if (!cost.HasValue || qty * cost.Value > 999999999.99m) return null;
            var exit = new StockExit(state.Exits.Length+1, DateTimeOffset.UtcNow, command.ExitKind,
                item.Sku, qty, refundValue??decimal.Round(qty * cost.Value, 2), command.PurchaseNumber, note, cash);
            return CommitCash(state with { Version = Guid.NewGuid(), Purchases = lots, Accounts = accounts,
                Exits = [..state.Exits, exit], Items = state.Items.Select(i => i == item ? i with { Stock = i.Stock - qty } : i).ToArray()
            }, "supplierRefund", cash, reference);
        }
    }
}
