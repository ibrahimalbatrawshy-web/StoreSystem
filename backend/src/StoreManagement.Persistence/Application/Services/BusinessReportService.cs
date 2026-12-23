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
    public decimal? Gross => MissingCosts == 0 ? NetSales - Cost : null;
    public decimal? Net => Gross - Expenses;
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
        return new Earnings(await sales.SumAsync(i => i.GrandTotal), await returns.SumAsync(r => r.GrandTotal),
            decimal.Round((sold?.Cost ?? 0) - (restored?.Cost ?? 0), 2), expenses,
            (sold?.Unknown ?? 0) + (restored?.Unknown ?? 0));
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
        var vendors = await (from i in db.PurchaseInvoices
            join s in db.Suppliers on i.SupplierId equals s.Id
            where i.Status == PurchaseDocumentStatus.Posted && i.GrandTotal > i.PaidTotal
            select new { Name = arabic ? s.NameAr ?? s.Name : s.Name, i.InvoiceNumber, i.InvoiceDateUtc,
                i.DueDateUtc, Balance = i.GrandTotal - i.PaidTotal }).ToListAsync();
        return buyers.Where(b => b.Balance > 0).Select(b => new DebtItem(false, b.Name, b.InvoiceNumber,
                b.InvoiceDateUtc.ToLocalTime(), b.Due?.ToLocalTime(), b.Balance))
            .Concat(vendors.Select(v => new DebtItem(true, v.Name, v.InvoiceNumber,
                v.InvoiceDateUtc.ToLocalTime(), v.DueDateUtc?.ToLocalTime(), v.Balance)))
            .OrderByDescending(i => i.Age).ToList();
    }
}
