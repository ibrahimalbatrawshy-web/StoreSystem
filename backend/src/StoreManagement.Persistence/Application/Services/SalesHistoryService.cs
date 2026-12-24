using StoreManagement.Persistence.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Sales;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Common;

namespace StoreManagement.Persistence.Application.Services;

public sealed record InvoiceHistoryItem(long Id, string Number, DateTime DateUtc, string? Customer, decimal Total, SalesDocumentStatus Status);
public sealed record ReturnableInvoiceLine(long ProductUnitId, string Product, string Unit, decimal Sold, decimal AlreadyReturned, decimal UnitPrice, decimal Total, decimal Refunded)
{
    public decimal Remaining => Math.Max(0m, Sold - AlreadyReturned);
    public decimal RefundFor(decimal quantity) => CalculateRefund(Total, Sold, AlreadyReturned + quantity, Refunded, UnitPrice);

    internal static decimal CalculateRefund(decimal total, decimal sold, decimal cumulativeQuantity, decimal refunded, decimal? price=null) =>
        price is > 0 && Domain.Trading.Money(price.Value*sold)==total
            ? Math.Max(0m,Domain.Trading.Money(price.Value*cumulativeQuantity)-refunded)
            :
        Domain.Trading.Portion(total,cumulativeQuantity,sold,refunded);
}
public sealed record PostedReturnItem(string Number, DateTime DateUtc, decimal Total);
public sealed record InvoiceReturns(IReadOnlyList<ReturnableInvoiceLine> Lines, IReadOnlyList<PostedReturnItem> Posted, string? BlockReason, decimal Outstanding = 0m, decimal? RemainingCash = null);
public sealed record ReturnItemRequest(long ProductUnitId, decimal Quantity, bool Resalable);
public sealed record InvoiceReturnRequest(long InvoiceId, Guid OperationId, IReadOnlyList<ReturnItemRequest> Items, decimal ExpectedRefund, decimal? ExpectedDebtReduction = null, decimal? ExpectedCash = null);

public sealed class SalesHistoryService(IDbContextFactory<StoreDbContext> dbFactory, IAuthorizationService _auth)
{
    internal static IQueryable<SalesInvoice> AccessibleInvoices(StoreDbContext db, IAuthorizationService auth)
    {
        var query = db.SalesInvoices.AsNoTracking();
        var userId = auth.CurrentUserId;
        return auth.IsInRole(AppRole.Manager) ? query : query.Where(i => i.CreatedByUserId == userId &&
            i.CustomerId == null && !db.SalesPayments.Any(p => p.SalesInvoiceId == i.Id &&
                p.PaymentMethod.MethodType != PaymentMethodType.Cash));
    }

    private IQueryable<SalesInvoice> VisibleInvoices(StoreDbContext db) => AccessibleInvoices(db, _auth);

    public const int PageSize = 50;
    public const short CashReturnReferenceType = 10;

    public async Task<IReadOnlyList<InvoiceHistoryItem>> SearchAsync(string search, long? beforeId, bool isArabic, CancellationToken ct = default)
    {
        await _auth.EnsureCurrentAsync(AppRole.Cashier, nameof(SearchAsync));
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var term = search.Trim();
        var invoices = VisibleInvoices(db);
        if (term.Length > 0)
            invoices = invoices.Where(i => i.InvoiceNumber.Contains(term));
        if (beforeId.HasValue)
            invoices = invoices.Where(i => i.Id < beforeId.Value);

        return await (from invoice in invoices
                      join customer in db.Customers.AsNoTracking() on invoice.CustomerId equals (long?)customer.Id into customers
                      from customer in customers.DefaultIfEmpty()
                      orderby invoice.Id descending
                      select new InvoiceHistoryItem(invoice.Id, invoice.InvoiceNumber, invoice.InvoiceDateUtc,
                          customer == null ? null : isArabic ? customer.NameAr ?? customer.Name : customer.Name,
                          invoice.GrandTotal, invoice.Status))
            .Take(PageSize + 1).ToListAsync(ct);
    }

    public async Task<InvoiceReturns> GetReturnsAsync(long invoiceId, CancellationToken ct = default)
    {
        await _auth.EnsureCurrentAsync(AppRole.Cashier, nameof(GetReturnsAsync));
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var invoice = await VisibleInvoices(db).Include(i => i.Lines).SingleAsync(i => i.Id == invoiceId, ct);
        var posted = PostedReturns(db, invoiceId).AsNoTracking();
        var prior = await posted.SelectMany(r => r.Lines).ToListAsync(ct);
        var returned = prior.ToLookup(l => l.ProductUnitId);
        var lines = invoice.Lines.OrderBy(l => l.Id).Select(l => new ReturnableInvoiceLine(
            l.ProductUnitId, l.ProductNameSnapshot, l.UnitNameSnapshot, l.Quantity,
            returned[l.ProductUnitId].Sum(r => r.Quantity), l.UnitPrice, l.LineTotal,
            returned[l.ProductUnitId].Sum(r => r.LineTotal))).ToList();
        var history = await posted.OrderByDescending(r => r.Id)
            .Select(r => new PostedReturnItem(r.ReturnNumber, r.CreatedAtUtc, r.GrandTotal)).ToListAsync(ct);
        var blockReason = _auth.IsInRole(AppRole.Manager) ? await GetBlockReasonAsync(db, invoice, ct) : "ManagerReturnsOnly";
        var cashAvailable = await MixedCashAsync(db,invoiceId,history.Sum(r => r.Total),ct);
        return new InvoiceReturns(lines, history, blockReason, blockReason == null && invoice.CustomerId.HasValue
            ? Math.Max(0, invoice.BalanceDue - history.Sum(r => r.Total)) : 0m,cashAvailable);
    }

    public async Task<Result<PostedReturnItem>> PostReturnAsync(InvoiceReturnRequest request, CancellationToken ct = default)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(PostReturnAsync));
        if (request.OperationId == Guid.Empty || request.Items.Count == 0
            || request.Items.Any(i => i.Quantity <= 0m || decimal.Round(i.Quantity, 3) != i.Quantity)
            || request.Items.Select(i => i.ProductUnitId).Distinct().Count() != request.Items.Count)
            return Failure("ReturnInvalidQuantity");

        var number = $"RTN-{request.OperationId:N}";
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var transaction = await CashDrawer.BeginPostingAsync(db, ct);
        var existing = await db.SalesReturns.Include(r => r.Lines).SingleOrDefaultAsync(r => r.ReturnNumber == number, ct);
        if (existing is not null)
        {
            var matches = existing.OriginalSalesInvoiceId == request.InvoiceId && existing.Status == SalesDocumentStatus.Posted
                && request.ExpectedRefund == existing.GrandTotal
                && existing.Lines.OrderBy(l => l.ProductUnitId).Select(l => new ReturnItemRequest(l.ProductUnitId, l.Quantity,
                    l.ReturnCondition == SalesReturnCondition.Resalable))
                    .SequenceEqual(request.Items.OrderBy(l => l.ProductUnitId));
            return matches ? Result.Success(ToPosted(existing)) : Failure("ReturnOperationConflict");
        }

        var invoice = await db.SalesInvoices.Include(i => i.Lines).SingleOrDefaultAsync(i => i.Id == request.InvoiceId, ct);
        if (invoice is null) return Failure("ReturnInvoiceMissing");
        var blockReason = await GetBlockReasonAsync(db, invoice, ct);
        if (blockReason is not null) return Failure(blockReason);

        var prior = await PostedReturns(db, invoice.Id).SelectMany(r => r.Lines).ToListAsync(ct);
        var priorByUnit = prior.ToLookup(l => l.ProductUnitId);
        var originalLines = invoice.Lines.ToDictionary(l => l.ProductUnitId);
        var document = new SalesReturn(number, invoice.WarehouseId, invoice.CustomerId, invoice.Id);
        foreach (var item in request.Items)
        {
            if (!originalLines.TryGetValue(item.ProductUnitId, out var original)) return Failure("ReturnInvalidQuantity");
            var scale=await db.ProductUnits.Where(u=>u.Id==item.ProductUnitId).Select(u=>u.Unit.DecimalPlaces).SingleAsync(ct);
            if(!Domain.Trading.Valid(item.Quantity,scale))return Failure("ReturnInvalidQuantity");
            var earlier = priorByUnit[item.ProductUnitId];
            var totalQuantity = earlier.Sum(l => l.Quantity) + item.Quantity;
            if (totalQuantity > original.Quantity) return Failure("ReturnQuantityExceeded");

            // Allocate the original line value and stock quantity cumulatively so splitting never over-refunds.
            var refund = ReturnableInvoiceLine.CalculateRefund(original.LineTotal, original.Quantity, totalQuantity, earlier.Sum(l => l.LineTotal), original.UnitPrice);
            var stockQuantity = decimal.Round(original.QuantityBase * totalQuantity / original.Quantity, 3) - earlier.Sum(l => l.QuantityBase);
            if (refund < 0m || stockQuantity <= 0m) return Failure("ReturnInvalidQuantity");

            var price = decimal.Round(refund / item.Quantity, 4);
            if (decimal.Round(price * item.Quantity, 2) != refund) return Failure("ReturnPricePrecision");
            document.AddLine(original.ProductId, item.ProductUnitId, item.Quantity, stockQuantity, price, 0m,
                item.Resalable ? SalesReturnCondition.Resalable : SalesReturnCondition.Damaged, original.CostAtSale);
        }

        if (document.GrandTotal + prior.Sum(l => l.LineTotal) > invoice.GrandTotal)
            return Failure("ReturnQuantityExceeded");
        if (request.ExpectedRefund != document.GrandTotal)
            return Failure("ReturnPriceChanged");
        var reduction = invoice.CustomerId.HasValue
            ? Math.Min(document.GrandTotal, Math.Max(0m, invoice.BalanceDue - prior.Sum(l => l.LineTotal))) : 0m;
        if (request.ExpectedDebtReduction is decimal expected && expected != reduction)
            return Failure("ReturnSplitChanged");
        var available = await MixedCashAsync(db,invoice.Id,prior.Sum(l => l.LineTotal),ct);
        var cash = Math.Min(available ?? decimal.MaxValue, document.GrandTotal - reduction);
        if (request.ExpectedCash is decimal preview && preview != cash) return Failure("ReturnSplitChanged");
        long? sessionId = null;
        if (cash > 0m)
        {
            var session = await CashDrawer.OpenSessions(db).SingleOrDefaultAsync(ct);
            if (session is null) return Failure("ReturnMissingShift");
            sessionId = session.Id;
            var netCash = await CashDrawer.ShiftMovements(db, session.Id)
                .SumAsync(t => (decimal?)(t.Direction == CashDirection.In ? t.Amount : -t.Amount), ct) ?? 0m;
            if (cash > session.OpeningBalance + netCash) return Failure("ReturnInsufficientCash");
        }

        document.Post();
        db.SalesReturns.Add(document);
        db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "Return", document.ReturnNumber, _auth.CurrentUserId));
        db.Entry(document).Property(r => r.CreatedByUserId).CurrentValue = _auth.CurrentUserId;
        await db.SaveChangesAsync(ct);

        var productIds = document.Lines.Where(l => l.ReturnCondition == SalesReturnCondition.Resalable)
            .Select(l => l.ProductId).Distinct().ToArray();
        var balances = await db.StockBalances.Where(b => b.WarehouseId == invoice.WarehouseId && productIds.Contains(b.ProductId))
            .ToDictionaryAsync(b => b.ProductId, ct);
        foreach (var line in document.Lines.Where(l => l.ReturnCondition == SalesReturnCondition.Resalable))
        {
            if (!balances.TryGetValue(line.ProductId, out var balance))
            {
                balance = new StockBalance(invoice.WarehouseId, line.ProductId);
                balances.Add(line.ProductId, balance);
                db.StockBalances.Add(balance);
            }
            var before = balance.QuantityBase;
            var cost = before < 0m && line.CostAtReturn.HasValue ? balance.AverageCostBase : line.CostAtReturn;
            balance.ApplyMovement(line.QuantityBase, cost, allowNegativeStock: true, DateTime.UtcNow);
            db.StockMovements.Add(new StockMovement(invoice.WarehouseId, line.ProductId, StockMovementType.SalesReturn,
                line.QuantityBase, before, balance.QuantityBase, cost, document.Id, line.Id));
        }

        if (reduction > 0m && invoice.CustomerId is long customerId)
        {
            var opening = await db.Customers.Where(c => c.Id == customerId).Select(c => c.OpeningBalance).SingleAsync(ct);
            var current = await db.CustomerTransactions.Where(t => t.CustomerId == customerId)
                .SumAsync(t => t.Debit - t.Credit, ct);
            db.CustomerTransactions.Add(new CustomerTransaction(customerId, CustomerTransactionType.SalesReturn,
                CashReturnReferenceType, document.Id, 0m, reduction, opening + current - reduction, document.CreatedAtUtc));
        }
        if (sessionId.HasValue)
            db.CashTransactions.Add(new CashTransaction(sessionId.Value, CashTransactionType.Adjustment, CashDirection.Out,
                cash, referenceType: CashReturnReferenceType, referenceId: document.Id,
                description: $"{number} / {invoice.InvoiceNumber}"));
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return Result.Success(ToPosted(document));
    }

    private static IQueryable<SalesReturn> PostedReturns(StoreDbContext db, long invoiceId) =>
        db.SalesReturns.Where(r => r.OriginalSalesInvoiceId == invoiceId && r.Status == SalesDocumentStatus.Posted);

    private static async Task<decimal?> MixedCashAsync(StoreDbContext db,long id,decimal refunded,CancellationToken ct)
    {
        var paid = await db.SalesPayments.Where(p => p.SalesInvoiceId == id && p.Status == PaymentStatus.Completed)
            .Select(p => new {p.Amount,p.PaymentMethod.MethodType}).ToListAsync(ct);
        return paid.Any(p => p.MethodType == PaymentMethodType.Card)
            ? Math.Max(0, paid.Where(p => p.MethodType == PaymentMethodType.Cash).Sum(p => p.Amount) - refunded) : null;
    }

    private static async Task<string?> GetBlockReasonAsync(StoreDbContext db, SalesInvoice invoice, CancellationToken ct)
    {
        if (invoice.Status != SalesDocumentStatus.Posted) return "ReturnPostedOnly";
        if (invoice.Lines.Count == 0 || invoice.Lines.Any(l => l.Quantity <= 0m || l.QuantityBase <= 0m
            || l.DiscountAmount != 0m || l.TaxRateSnapshot != 0m)
            || invoice.Lines.Select(l => l.ProductUnitId).Distinct().Count() != invoice.Lines.Count)
            return "ReturnUnsupportedInvoice";

        var payments = await db.SalesPayments.Where(p => p.SalesInvoiceId == invoice.Id && p.Status == PaymentStatus.Completed)
            .Select(p => new { p.Amount, p.PaymentMethod.MethodType, p.PaymentMethod.AffectsCashDrawer }).ToListAsync(ct);
        if (payments.Sum(p => p.Amount) < invoice.GrandTotal &&
            payments.All(p => p.MethodType == PaymentMethodType.Cash && p.AffectsCashDrawer) &&
            invoice.CustomerId.HasValue && invoice.GrandTotal > 0m &&
            await db.CustomerTransactions.AnyAsync(t => t.CustomerId == invoice.CustomerId &&
                t.TransactionType == CustomerTransactionType.Sale && t.ReferenceId == invoice.Id &&
                t.ReferenceType == 2 && t.Debit == invoice.GrandTotal, ct)) return null;
        return invoice.GrandTotal > 0m && payments.Count > 0
            && payments.All(p => p.MethodType == PaymentMethodType.Cash && p.AffectsCashDrawer ||
                p.MethodType == PaymentMethodType.Card && !p.AffectsCashDrawer)
            && payments.Sum(p => p.Amount) == invoice.GrandTotal
            ? null : "ReturnCashOnly";
    }

    private static PostedReturnItem ToPosted(SalesReturn document) =>
        new(document.ReturnNumber, document.CreatedAtUtc, document.GrandTotal);

    private static Result<PostedReturnItem> Failure(string key) => Result.Failure<PostedReturnItem>(key, key);
}
