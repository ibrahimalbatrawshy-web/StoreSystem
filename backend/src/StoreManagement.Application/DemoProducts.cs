using StoreManagement.Domain.Catalog;

namespace StoreManagement.Application;

public record ProductCommand(Guid Version, string Operation, string? Sku = null,
    string? Name = null, string? Category = null, string? Barcode = null,
    decimal? Price = null, string? Unit = null, decimal? OpeningStock = null, decimal? OpeningCost = null, SellingPlan? Plan = null, string[]? Aliases = null);

public sealed partial class DemoStore
{
    public Snapshot? UpdateProduct(ProductCommand command)
    {
        lock (gate)
        {
            if (command.Version != state.Version) return null;
            var items = state.Items;
            var current = items.FirstOrDefault(i => i.Sku == command.Sku);
            if (command.OpeningCost is decimal cost &&
                (cost is <= 0 or > 1000000 || decimal.Round(cost, 2) != cost ||
                 current?.LastCost != null || current?.OpeningCost != null ||
                 command.Operation is not ("create" or "edit"))) return null;
            Item next;
            if (command.Operation is "archive" or "restore")
            {
                var archive = command.Operation == "archive";
                if (current is null || current.Archived == archive || (archive && state.Operations.Stock.Any(b=>b.Sku==current.Sku))) return null;
                next = current with { Archived = archive };
            }
            else
            {
                var name = command.Name?.Trim();
                var category = command.Category?.Trim();
                var barcode = command.Barcode?.Trim();
                if (name is not { Length: >= 1 and <= 100 } || name.Any(char.IsControl)
                    || category is not { Length: >= 1 and <= 60 } || category.Any(char.IsControl)
                    || barcode is not { Length: >= 6 and <= 20 } || !barcode.All(char.IsAsciiDigit)
                    || items.Any(i => i.Sku != command.Sku && i.Barcode == barcode)
                    || command.Price is not decimal price || price is <= 0 or > 1000000
                    || decimal.Round(price, 2) != price) return null;

                var plan = command.Plan ?? current?.Plan;
                var aliases = command.Aliases ?? current?.Aliases ?? [];
                if (plan?.Valid(price) == false || aliases.Length > 20 ||
                    aliases.Any(c => c is not { Length: >= 6 and <= 20 } || !c.All(char.IsAsciiDigit))) return null;
                var codes = aliases.Append(barcode).ToHashSet();
                if (codes.Count != aliases.Length + 1 || items.Any(i => i.Sku != command.Sku &&
                    (codes.Contains(i.Barcode) || i.Aliases?.Any(codes.Contains) == true))) return null;

                if (command.Operation == "create" && command.Sku is null)
                {
                    if (items.Length >= (state.DemoOpening == 0m ? 100000 : 1000) || command.Unit is not ("PCS" or "KG")
                        || command.OpeningStock is not decimal stock || stock is < 0 or > 1000000
                        || decimal.Round(stock,command.Unit=="KG"?3:0) != stock) return null;
                    next = new($"WEB-{items.Length + 1:D4}", name, category, command.Unit, barcode, price, stock,
                        OpeningCost: command.OpeningCost);
                }
                else if (command.Operation == "edit" && current is { Archived: false }
                    && command.Unit is null && command.OpeningStock is null)
                    next = current with { Name = name, Category = category, Barcode = barcode, Price = price,
                        OpeningCost = command.OpeningCost ?? current.OpeningCost };
                else return null;
                next = next with { Plan = plan, Aliases = aliases.Length == 0 ? null : aliases.ToArray() };
            }

            // Never mutate the shared seed or a snapshot returned to another request.
            Item[] updated = current is null ? [next, .. items]
                : items.Select(i => i == current ? next : i).ToArray();
            return state = state with { Version = Guid.NewGuid(), Items = updated };
        }
    }
}
