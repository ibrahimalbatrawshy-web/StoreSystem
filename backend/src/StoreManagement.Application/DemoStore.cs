using StoreManagement.Domain.Catalog;

namespace StoreManagement.Application;

public record Item(string Sku, string Name, string Category, string Unit, string Barcode, decimal Price, decimal Stock, bool Archived = false, decimal? LastCost = null, decimal? OpeningCost = null);
public record OrderLine(string Sku, int Quantity);
public record Order(Guid Version, OrderLine[] Lines, int? AccountId = null, decimal Paid = 0, DateOnly? Due = null, bool Card = false, bool ChangedItemsOnly = false);
public record BasketCommand(Guid Version, string BasketAction, Guid? Id = null, OrderLine[]? Lines = null,
    int? AccountId = null, decimal Paid = 0, DateOnly? Due = null, bool Card = false);
public record HeldBasket(Guid Id, DateTimeOffset CreatedAt, OrderLine[] Lines, int? AccountId, decimal Paid, DateOnly? Due, bool Card);
public record SaleLine(string Sku, string Name, string Unit, decimal Price, int Quantity,
    decimal? UnitCost, int Returned = 0, int Damaged = 0);
public record Invoice(int Number, DateTimeOffset CreatedAt, SaleLine[] Lines,
    int? AccountId = null, string? AccountName = null, decimal Outstanding = 0, DateOnly? Due = null)
{
    public string? SoldBy { get; init; }
    public string? SoldAs { get; init; }
    public bool Card { get; init; }
    public decimal Total => Lines.Sum(line => line.Price * line.Quantity);
    public decimal Refunded => Lines.Sum(line => line.Price * line.Returned);
}
public record Refund(Guid Version, int Number, OrderLine[] Lines, bool Restock);
public record Snapshot(Guid Version, Item[] Items, decimal Sales, Invoice[] Invoices, CreditAccount[] Accounts)
{
    // Invoice numbers are contiguous. A persistent workspace can load only the latest window.
    public int Receipts => Invoices.LastOrDefault()?.Number ?? 0;
    public Purchase[] Purchases { get; init; } = [];
    public HeldBasket[] Baskets { get; init; } = [];
    public StockCount[] StockCounts { get; init; } = [];
    public DemoShift[] Shifts { get; init; } = [];
    public decimal DemoOpening { get; init; } = 1000m;
}

public sealed partial class DemoStore
{
    private readonly Lock gate = new();
    private Snapshot state;

    public DemoStore(Item[] seed) => state = new(Guid.NewGuid(), seed, 0, [], []);
    public DemoStore(Snapshot saved) => state = saved;

    public Snapshot Read()
    {
        lock (gate) return state;
    }

    public Snapshot? ChangeBasket(BasketCommand command)
    {
        lock (gate)
        {
            if (command.Version != state.Version) return null;
            var current = state.Baskets;
            var existing = current.FirstOrDefault(b => b.Id == command.Id);
            if (command.BasketAction == "discard" && existing != null)
                return state = state with { Version = Guid.NewGuid(), Baskets = current.Where(b => b.Id != existing.Id).ToArray() };
            var save = command.BasketAction == "hold";
            if (save ? current.Length >= 30 || command.Id != null : command.BasketAction != "resume" || existing == null)
                return null;
            var lines = save ? command.Lines : existing!.Lines;
            if (lines is not { Length: > 0 and <= 600 }) return null;
            var products = state.Items.ToDictionary(i => i.Sku);
            var seen = new HashSet<string>();
            decimal total = 0;
            foreach (var line in lines)
            {
                if (line == null || string.IsNullOrEmpty(line.Sku) || !seen.Add(line.Sku) ||
                    !products.TryGetValue(line.Sku, out var item) || item.Archived ||
                    line.Quantity <= 0 || line.Quantity > item.Stock) return null;
                total += item.Price * line.Quantity;
            }
            if (!save)
                return state = state with { Version = Guid.NewGuid(), Baskets = current.Where(b => b.Id != existing!.Id).ToArray() };
            if (command.AccountId is int accountId)
            {
                if (command.Card || !state.Accounts.Any(a => a.Id == accountId && a.Kind != "supplier") ||
                    command.Paid < 0 || command.Paid >= total || decimal.Round(command.Paid, 2) != command.Paid) return null;
            }
            else if (command.Paid != 0 || command.Due != null) return null;
            var held = new HeldBasket(Guid.NewGuid(), DateTimeOffset.UtcNow, lines, command.AccountId, command.Paid, command.Due, command.Card);
            return state = state with { Version = Guid.NewGuid(), Baskets = [held, .. current] };
        }
    }

    // A revision is consumed exactly once, even across concurrent tabs.
    public Snapshot? Checkout(Order order, string? soldBy = null, string? soldAs = null, string drawer = "")
    {
        lock (gate)
        {
            if (order.Version != state.Version || order.Lines is not { Length: > 0 and <= 600 })
                return null;

            var remaining = state.Items.ToDictionary(i => i.Sku);
            var seen = new HashSet<string>();
            var lines = new List<SaleLine>();
            foreach (var line in order.Lines)
            {
                if (line is null || string.IsNullOrEmpty(line.Sku) || !seen.Add(line.Sku)
                    || !remaining.TryGetValue(line.Sku, out var item)
                    || item.Archived || line.Quantity <= 0 || line.Quantity > item.Stock)
                    return null;

                // Later purchases must not reprice past sales or returns.
                lines.Add(new(item.Sku, item.Name, item.Unit, item.Price, line.Quantity,
                    item.LastCost ?? item.OpeningCost));
                remaining[line.Sku] = item with { Stock = item.Stock - line.Quantity };
            }

            var invoice = new Invoice(state.Receipts + 1, DateTimeOffset.UtcNow, lines.ToArray())
                { SoldBy = soldBy, SoldAs = soldAs, Card = order.Card };
            if (order.Card && order.AccountId != null) return null;
            var accounts = state.Accounts;
            if (order.AccountId is int id)
            {
                var account = accounts.FirstOrDefault(a => a.Id == id);
                if (account is null || account.Kind == "supplier" || order.Paid < 0 ||
                    order.Paid >= invoice.Total || decimal.Round(order.Paid, 2) != order.Paid) return null;
                var credit = invoice.Total - order.Paid;
                if (account.CreditLimit is decimal limit && account.Balance + credit > limit)
                    throw new CreditLimitExceededException();
                invoice = invoice with { AccountId = id, AccountName = account.Name, Outstanding = credit, Due = order.Due };
                accounts = Append(account, new("sale", $"#{invoice.Number}", credit, order.Due, invoice.Number));
            }
            else if (order.Paid != 0 || order.Due != null) return null;
            return CommitCash(state with { Version = Guid.NewGuid(), Items = remaining.Values.ToArray(),
                Sales = state.Sales + invoice.Total, Invoices = [.. state.Invoices, invoice], Accounts = accounts },
                order.AccountId == null ? "sale" : "advance", order.Card ? 0 : invoice.Total - invoice.Outstanding, $"#{invoice.Number}", drawer);
        }
    }

    public Snapshot? ReturnSale(Refund request)
    {
        lock (gate)
        {
            if (request.Version != state.Version || request.Number < 1 || request.Number > state.Receipts
                || request.Lines is not { Length: > 0 and <= 600 })
                return null;

            int index = Array.FindIndex(state.Invoices, i => i.Number == request.Number);
            if (index < 0) return null;
            var invoice = state.Invoices[index];
            var lines = invoice.Lines.ToDictionary(line => line.Sku);
            var stock = state.Items.ToDictionary(item => item.Sku);
            var seen = new HashSet<string>();
            decimal amount = 0;
            foreach (var entry in request.Lines)
            {
                if (entry is null || string.IsNullOrEmpty(entry.Sku) || !seen.Add(entry.Sku)
                    || !lines.TryGetValue(entry.Sku, out var line) || entry.Quantity <= 0
                    || entry.Quantity > line.Quantity - line.Returned)
                    return null;

                amount += line.Price * entry.Quantity;
                lines[entry.Sku] = line with
                {
                    Returned = line.Returned + entry.Quantity,
                    Damaged = line.Damaged + (request.Restock ? 0 : entry.Quantity)
                };
                if (request.Restock)
                {
                    var item = stock[entry.Sku];
                    stock[entry.Sku] = item with { Stock = item.Stock + entry.Quantity };
                }
            }

            var invoices = state.Invoices.ToArray();
            var reduction = Math.Min(invoice.Outstanding, amount);
            var accounts = state.Accounts;
            if (reduction > 0)
            {
                var account = accounts.Single(a => a.Id == invoice.AccountId);
                accounts = Append(account, new("return", $"#{invoice.Number}", -reduction, null, invoice.Number));
            }
            invoices[index] = invoice with { Lines = lines.Values.ToArray(), Outstanding = invoice.Outstanding - reduction };
            return CommitCash(state with { Version = Guid.NewGuid(), Items = stock.Values.ToArray(),
                Sales = state.Sales - amount, Invoices = invoices, Accounts = accounts },
                "refund", invoice.Card ? 0 : reduction - amount, $"#{invoice.Number}");
        }
    }

    public static Item[] ValidateSeed(Item[] items)
    {
        var pieces = new Unit("PCS", "قطعة", UnitKind.Count);
        var kilos = new Unit("KG", "كجم", UnitKind.Mass, decimalPlaces: 3);
        var codes = new HashSet<string>();
        var barcodes = new HashSet<string>();
        foreach (var item in items)
        {
            var product = new Product(item.Sku, item.Name, new Category(item.Category, item.Category),
                item.Unit == "KG" ? kilos : pieces);
            var unit = product.ProductUnits.Single();
            unit.SetDefaultPrices(null, item.Price);
            product.AddBarcode(unit, item.Barcode, BarcodeType.Ean13, true);
            if (!codes.Add(product.SKU) || !barcodes.Add(item.Barcode) || item.Stock < 0)
                throw new InvalidDataException(item.Sku);
        }
        return items;
    }
}
