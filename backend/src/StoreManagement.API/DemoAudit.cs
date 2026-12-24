using StoreManagement.Application;

internal record AuditEntry(int Id, DateTimeOffset At, string Actor, string Category,
    string Title, string Summary, string[] Details, string? Employee);

// Accessed only under DemoSession.Gate. Keep this data separate from cashier projections.
internal sealed class DemoAudit
{
    private const int Capacity = 250;
    private readonly Queue<AuditEntry> entries = new();
    private int sequence;
    public string? Employee { get; set; }
    public int Sequence => sequence;
    public IEnumerable<AuditEntry> Since(int id) => entries.Where(e => e.Id > id);

    public void Restore(IEnumerable<AuditEntry> recent)
    {
        entries.Clear();
        sequence = 0;
        foreach (var entry in recent)
        {
            entries.Enqueue(entry);
            sequence = entry.Id;
        }
    }

    public object Read() => new { capacity = Capacity, total = sequence, entries = entries.Reverse().ToArray() };

    public void Record(string actor, string category, string title, string summary, params string[] details)
    {
        if (entries.Count == Capacity) entries.Dequeue();
        entries.Enqueue(new(++sequence, DateTimeOffset.UtcNow, actor, category, title, summary, details, Employee));
    }

    public void Reset(string actor)
    {
        entries.Clear();
        sequence = 0;
        Record(actor, "staff", "بدء تجربة جديدة", "تمت إعادة ضبط بيانات الجلسة");
    }

    private static string Money(decimal value) => FormattableString.Invariant($"{value:0.00} ج.م");
    private static string Limit(decimal? value) => value is decimal n ? Money(n) : "بدون حد";

    public void Track(string actor, object? input, Snapshot before, Snapshot after)
    {
        switch (input)
        {
            case StoreCommand inputCommand:
                Record(actor,"staff","إدارة النشاط",inputCommand.Control,
                    inputCommand.Control=="transfer" ? $"{inputCommand.Sku} • {inputCommand.Quantity} • {inputCommand.From} → {inputCommand.To}" : inputCommand.Name??"");
                break;
            case BasketCommand basket:
                var held = basket.BasketAction == "hold" ? after.Baskets[0] : before.Baskets.Single(b => b.Id == basket.Id);
                Record(actor, "sales", basket.BasketAction switch { "hold" => "تعليق فاتورة", "resume" => "استرجاع فاتورة معلقة", _ => "إلغاء فاتورة معلقة" },
                    $"#{held.Id.ToString("N")[..8]} • {held.Lines.Length} بند", held.Lines.Select(l => $"{l.Sku} × {l.Quantity}").ToArray());
                break;
            case Order:
                var sale = after.Invoices[^1];
                Record(actor, "sales", sale.CardPart>0 ? $"نقدي {Money(sale.CashPaid)} وبطاقة {Money(sale.CardPart)}" : sale.Card ? "بيع بالبطاقة" : sale.AccountId is null ? "بيع نقدي" : "بيع آجل",
                    $"فاتورة #{sale.Number} • {Money(sale.Total)}" +
                    (sale.AccountId is null ? "" : $" • {sale.AccountName} • المتبقي {Money(sale.Outstanding)}"),
                    sale.Lines.Select(l => $"{l.Name} • {l.Sku} • {l.Quantity} × {Money(l.Price)}").ToArray());
                break;
            case Refund refund:
                var previous = before.Invoices.Single(i => i.Number == refund.Number);
                var invoice = after.Invoices.Single(i => i.Number == refund.Number);
                var amount = invoice.Refunded - previous.Refunded;
                var reduction = previous.Outstanding - invoice.Outstanding;
                var cashRefund = Math.Min(amount, Math.Max(0, invoice.CashPaid - previous.Refunded));
                Record(actor, "returns", refund.Restock ? "مرتجع للمخزون" : "مرتجع تالف",
                    invoice.CardPart>0 ? $"فاتورة #{invoice.Number} • نقدي {Money(cashRefund)} • رد للبطاقة {Money(amount-cashRefund)}" :
                    invoice.Card ? $"فاتورة #{invoice.Number} • رد للبطاقة {Money(amount)}" :
                        $"فاتورة #{invoice.Number} • رد نقدي {Money(amount - reduction)} • خصم من الآجل {Money(reduction)}",
                    refund.Lines.Select(l => $"{l.Sku} • الكمية {l.Quantity}").ToArray());
                break;
            case ProductCommand product:
                var item = product.Operation == "create" ? after.Items[0] : after.Items.Single(i => i.Sku == product.Sku);
                var title = product.Operation switch
                {
                    "create" => "إضافة صنف", "edit" => "تعديل صنف", "archive" => "أرشفة صنف", _ => "استعادة صنف"
                };
                var changes = new List<string>();
                if (product.Operation == "edit")
                {
                    var old = before.Items.Single(i => i.Sku == item.Sku);
                    if (old.Price != item.Price) changes.Add($"السعر من {Money(old.Price)} إلى {Money(item.Price)}");
                    if (old.Name != item.Name) changes.Add($"الاسم السابق {old.Name}");
                    if (old.Category != item.Category) changes.Add($"الفئة من {old.Category} إلى {item.Category}");
                    if (old.Plan != item.Plan && (old.Plan ?? new()) != (item.Plan ?? new())) changes.Add("تعديل سعر الجملة أو العرض");
                    if (!(old.Aliases ?? []).SequenceEqual(item.Aliases ?? [])) changes.Add("تعديل الباركودات الإضافية");
                    if (old.Barcode != item.Barcode) changes.Add($"الباركود من {old.Barcode} إلى {item.Barcode}");
                    if (old.OpeningCost != item.OpeningCost && item.OpeningCost is decimal cost)
                        changes.Add($"التكلفة الافتتاحية {Money(cost)}");
                }
                if (product.Operation == "create") changes.Add($"الرصيد الافتتاحي {item.Stock} • السعر {Money(item.Price)}");
                Record(actor, "stock", title, $"{item.Name} • {item.Sku}", changes.ToArray());
                break;
            case StockCountCommand:
                var count = after.StockCounts[^1];
                Record(actor, "stock", "اعتماد جرد", $"جرد #{count.Number} • {count.Reason}",
                    count.Lines.Select(l => $"{l.Name} • {l.Sku} • من {l.Before} إلى {l.Counted}").ToArray());
                break;
            case ExitCommand:
                var exit = after.Exits[^1];
                Record(actor, "stock", exit.ExitKind == "supplier" ? "مرتجع مورد" : "هالك",
                    $"#{exit.Number} • {exit.Sku} × {exit.Quantity} • {Money(exit.Value)} • {exit.Note}");
                break;
            case PurchaseCommand:
                var purchase = after.Purchases[^1];
                var supplier = after.Accounts.Single(a => a.Id == purchase.SupplierId);
                Record(actor, "purchases", "استلام مشتريات",
                    $"{supplier.Name} • {purchase.Reference} • {Money(purchase.Total)} • المدفوع {Money(purchase.Paid)}",
                    purchase.Lines.Select(l => $"{l.Name} • {l.Sku} • {l.Quantity} × {Money(l.Cost)}").ToArray());
                break;
            case AccountCommand command:
                var account = command.Action == "create" ? after.Accounts[^1] : after.Accounts.Single(a => a.Id == command.AccountId);
                var label = $"{account.Name} (#{account.Id})";
                if(command.Action=="payment" && command.OldestFirst)
                {
                    var prior=before.Accounts.Single(a=>a.Id==account.Id);
                    Record(actor,"accounts",account.Kind=="supplier"?"سداد للمورد":"تحصيل دفعة",
                        $"{label} • {Money(command.Amount)}",account.Entries.Skip(prior.Entries.Length)
                        .Select(e=>$"{e.Reference} • {Money(-e.Amount)}").ToArray());
                }
                else if (command.Action == "create")
                    Record(actor, "accounts", "إضافة حساب", label);
                else if (command.Action is "setLimit" or "removeLimit")
                {
                    var change = account.LimitChanges[^1];
                    Record(actor, "accounts", "تعديل الحد الائتماني", label,
                        $"من {Limit(change.Previous)} إلى {Limit(change.Current)}");
                }
                else
                {
                    var entry = account.Entries[^1];
                    Record(actor, "accounts", command.Action == "debt" ? "مديونية مورد" :
                        account.Kind == "supplier" ? "سداد للمورد" : "تحصيل دفعة",
                        $"{label} • {entry.Reference} • {Money(Math.Abs(entry.Amount))}",
                        $"الرصيد من {Money(account.Balance-entry.Amount)} إلى {Money(account.Balance)}");
                }
                break;
            case CashCommand cash:
                var shift = after.Shifts.Last(s => s.Drawer == cash.Drawer);
                var action = cash.CashAction switch
                {
                    "open" => "فتح وردية", "close" => "إقفال وردية", "expense" => "مصروف", _ => "إيداع"
                };
                Record(actor, "cash", action, (shift.Drawer.Length > 0 ? shift.Drawer + " • " : "") + $"وردية #{shift.Number} • {Money(cash.Amount)}" +
                    (cash.CashAction is "expense" or "deposit" ? $" • {cash.Note?.Trim()}" : "") +
                    (shift.Difference is decimal diff ? $" • الفرق {Money(diff)}" : ""));
                break;
        }
    }
}
