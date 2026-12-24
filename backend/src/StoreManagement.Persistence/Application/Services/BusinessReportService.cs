using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Domain.Sales;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Interfaces;

namespace StoreManagement.Persistence.Application.Services;

public sealed record Earnings(decimal Sales, decimal Returns, decimal Cost, decimal Expenses, int MissingCosts)
{
    public decimal NetSales => Sales - Returns;
    public decimal IncludedTax { get; init; }
    public decimal? Gross => MissingCosts == 0 ? NetSales - IncludedTax - Cost : null;
    public decimal WriteOffs { get; init; }
    public decimal? Net => Gross - Expenses - WriteOffs;
}

public sealed record DebtItem(bool Supplier, string Name, string Number, DateTime Issued, DateTime? Due, decimal Balance)
{
    public int Age => Math.Max(0, (DateTime.Today - Issued.Date).Days);
    public int? Overdue => Due.HasValue ? Math.Max(0, (DateTime.Today - Due.Value.Date).Days) : null;
}

public sealed class BusinessReportService(IDbContextFactory<StoreDbContext> factory, IAuthorizationService auth)
{
    public async Task<Earnings> EarningsAsync(DateTime from, DateTime to)
    {
        await auth.EnsureCurrentAsync(AppRole.Manager, nameof(EarningsAsync));
        if (from.Date > to.Date) throw new ArgumentException("Invalid date range");
        var start = from.Date.ToUniversalTime();
        var end = to.Date.AddDays(1).ToUniversalTime();
        await using var db = await factory.CreateDbContextAsync();
        var sales = db.SalesInvoices.Where(i => i.InvoiceDateUtc >= start && i.InvoiceDateUtc < end &&
            (i.Status == SalesDocumentStatus.Posted || i.Status == SalesDocumentStatus.Returned));
        var returns = db.SalesReturns.Where(r => r.Status == SalesDocumentStatus.Posted &&
            r.CreatedAtUtc >= start && r.CreatedAtUtc < end);
        var sold = await sales.SelectMany(i => i.Lines).GroupBy(l => 1)
            .Select(g => new { Cost = g.Sum(l => l.QuantityBase * (l.CostAtSale ?? 0m)),
                Unknown = g.Count(l => !l.CostAtSale.HasValue) }).SingleOrDefaultAsync();
        // Damaged units don't go back into inventory, so their cost stays in the period of sale.
        var restored = await returns.SelectMany(r => r.Lines).Where(l => l.ReturnCondition == SalesReturnCondition.Resalable)
            .GroupBy(l => 1).Select(g => new { Cost = g.Sum(l => l.QuantityBase * (l.CostAtReturn ?? 0m)),
                Unknown = g.Count(l => !l.CostAtReturn.HasValue) }).SingleOrDefaultAsync();
        var expenses = await db.Expenses.Where(e => e.Status == ExpenseStatus.Posted &&
            e.ExpenseDateUtc >= start && e.ExpenseDateUtc < end).SumAsync(e => e.Amount);
        var losses = await db.StockAdjustmentDocuments.Where(d =>
            d.Status == Domain.Inventory.InventoryDocumentStatus.Posted && d.PostedAtUtc >= start && d.PostedAtUtc < end &&
            (d.ReasonCode == Domain.Inventory.StockAdjustmentReason.Damage ||
             d.ReasonCode == Domain.Inventory.StockAdjustmentReason.Expiry ||
             d.ReasonCode == Domain.Inventory.StockAdjustmentReason.Loss))
            .SelectMany(d => d.Lines).Where(l => l.QuantityDeltaBase < 0)
            .SumAsync(l => -l.QuantityDeltaBase * (l.UnitCostBase ?? 0m));
        // Reverse only the tax on refunds posted in this period, at the original rate.
        var taxable=await (from invoice in db.SalesInvoices
            join entry in db.AuditEntries on invoice.InvoiceNumber equals entry.EntityId
            where entry.EntityName=="Desktop" && entry.Action=="Sale" && entry.NewValuesJson!=null &&
                invoice.InvoiceDateUtc<end && (invoice.Status==SalesDocumentStatus.Posted || invoice.Status==SalesDocumentStatus.Returned)
                && (invoice.InvoiceDateUtc>=start || returns.Any(r=>r.OriginalSalesInvoiceId==invoice.Id))
            select new { invoice.GrandTotal,invoice.InvoiceDateUtc,entry.NewValuesJson,
                Previous=db.SalesReturns.Where(r=>r.Status==SalesDocumentStatus.Posted && r.OriginalSalesInvoiceId==invoice.Id && r.CreatedAtUtc<start)
                    .Sum(r=>(decimal?)r.GrandTotal)??0,
                Current=returns.Where(r=>r.OriginalSalesInvoiceId==invoice.Id).Sum(r=>(decimal?)r.GrandTotal)??0
            }).ToListAsync();
        var tax=taxable.Sum(i=>
        {
            var profile=System.Text.Json.JsonSerializer.Deserialize<Domain.StoreProfile>(i.NewValuesJson!)!;
            var before=i.GrandTotal-i.Previous;
            return profile.Included(before-i.Current)-(i.InvoiceDateUtc<start?profile.Included(before):0);
        });
        return new Earnings(await sales.SumAsync(i => i.GrandTotal), await returns.SumAsync(r => r.GrandTotal),
            decimal.Round((sold?.Cost ?? 0) - (restored?.Cost ?? 0), 2), expenses,
            (sold?.Unknown ?? 0) + (restored?.Unknown ?? 0)) { IncludedTax=tax, WriteOffs = decimal.Round(losses, 2) };
    }

    public async Task<List<DebtItem>> OpenInvoicesAsync(bool arabic)
    {
        await auth.EnsureCurrentAsync(AppRole.Manager, nameof(OpenInvoicesAsync));
        await using var db = await factory.CreateDbContextAsync();
        var buyers = await (from i in db.SalesInvoices
            join c in db.Customers on i.CustomerId equals c.Id
            where i.Status == SalesDocumentStatus.Posted && i.GrandTotal > i.PaidTotal
            select new
            {
                Name = arabic ? c.NameAr ?? c.Name : c.Name, i.InvoiceNumber, i.InvoiceDateUtc,
                Due = db.CustomerTransactions.Where(t => t.CustomerId == c.Id && t.ReferenceId == i.Id &&
                    t.TransactionType == CustomerTransactionType.Sale && t.ReferenceType == 2).Select(t => t.DueDateUtc).FirstOrDefault(),
                Balance = i.GrandTotal - i.PaidTotal - db.SalesReturns.Where(r => r.OriginalSalesInvoiceId == i.Id &&
                    r.Status == SalesDocumentStatus.Posted).Sum(r => r.GrandTotal)
            }).ToListAsync();
        var vendors = await (from i in db.SupplierDues()
            join s in db.Suppliers on i.SupplierId equals s.Id
            where i.GrandTotal > i.PaidTotal
            select new { Name = arabic ? s.NameAr ?? s.Name : s.Name, i.InvoiceNumber, i.InvoiceDateUtc,
                i.DueDateUtc, Balance = i.GrandTotal - i.PaidTotal }).ToListAsync();
        return buyers.Where(b => b.Balance > 0).Select(b => new DebtItem(false, b.Name, b.InvoiceNumber,
                b.InvoiceDateUtc.ToLocalTime(), b.Due?.ToLocalTime(), b.Balance))
            .Concat(vendors.Select(v => new DebtItem(true, v.Name, v.InvoiceNumber,
                v.InvoiceDateUtc.ToLocalTime(), v.DueDateUtc?.ToLocalTime(), v.Balance)))
            .OrderByDescending(i => i.Age).ToList();
    }
}
